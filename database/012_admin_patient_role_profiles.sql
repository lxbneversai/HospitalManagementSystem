-- Run after 007_admin_account_permissions.sql (and the other installed migrations).
begin;

create or replace function public.hms_admin_patient_role_profiles(p_id uuid)
returns table(id uuid, patient_code text, full_name text, is_linked boolean)
language plpgsql stable security definer set search_path = '' as $$
declare
    v_actor uuid := public.hms_admin_require_user();
    v_link_count bigint;
begin
    if p_id is null then
        raise exception 'HMS: Không xác định được tài khoản.';
    end if;
    if p_id = v_actor then
        raise exception 'HMS: Không thể thay đổi vai trò của admin đang đăng nhập.';
    end if;
    if not exists (select 1 from public.user_accounts a where a.id = p_id) then
        raise exception 'HMS: Không tìm thấy tài khoản.';
    end if;

    select count(*) into v_link_count from public.patients p where p.user_id = p_id;
    if v_link_count > 1 then
        raise exception 'HMS: Tài khoản đang liên kết nhiều hồ sơ bệnh nhân. Hãy kiểm tra dữ liệu.';
    end if;

    return query
    select p.id, p.patient_code::text, p.full_name::text, p.user_id is not null
    from public.patients p
    where p.user_id = p_id or (v_link_count = 0 and p.user_id is null)
    order by p.full_name, p.patient_code, p.id;
end;
$$;

create or replace function public.hms_admin_assign_patient_role(p_id uuid, p_profile_id uuid)
returns table(id uuid, email text, role text, is_locked boolean, created_at timestamptz, full_name text)
language plpgsql security definer set search_path = '' as $$
declare
    v_actor uuid;
    v_profile_owner uuid;
begin
    v_actor := public.hms_admin_require_user();
    if p_id is null or p_profile_id is null then
        raise exception 'HMS: Hãy chọn tài khoản và hồ sơ bệnh nhân hợp lệ.';
    end if;
    if p_id = v_actor then
        raise exception 'HMS: Không thể thay đổi vai trò của admin đang đăng nhập.';
    end if;

    -- Lock Auth before the admin advisory lock, as the Auth update trigger does.
    -- NO KEY UPDATE also serializes hms_insert_patient_for_user without blocking FK checks.
    perform 1 from auth.users u where u.id = p_id for no key update;
    if not found then
        raise exception 'HMS: Không tìm thấy tài khoản đăng nhập.';
    end if;
    perform pg_advisory_xact_lock(728041506);
    perform public.hms_admin_require_user();
    select p.user_id into v_profile_owner from public.patients p where p.id = p_profile_id for update;
    if not found then
        raise exception 'HMS: Không tìm thấy hồ sơ bệnh nhân đã chọn. Bấm Tải lại hồ sơ.';
    end if;
    if v_profile_owner is not null and v_profile_owner <> p_id then
        raise exception 'HMS: Hồ sơ bệnh nhân đã liên kết với tài khoản khác. Bấm Tải lại hồ sơ.';
    end if;
    if exists (select 1 from public.patients p where p.user_id = p_id and p.id <> p_profile_id) then
        raise exception 'HMS: Tài khoản đã liên kết với một hồ sơ bệnh nhân khác. Bấm Tải lại hồ sơ.';
    end if;

    if v_profile_owner is null then
        update public.patients p set user_id = p_id where p.id = p_profile_id;
    end if;

    -- Shared role rules preserve the lock state and protect the current and last active admin.
    -- A rejected role change also rolls back the profile link.
    return query
    select changed.* from public.hms_admin_set_account_role(p_id, 'patient') changed;
    if not found then
        raise exception 'HMS: Không hoàn tất được việc phân quyền bệnh nhân.';
    end if;

    if v_profile_owner is null then
        insert into public.audit_logs(patient_id, changed_by, action, details)
        values (p_profile_id, v_actor, 'admin_patient_profile_linked',
            jsonb_build_object('account_id', p_id, 'patient_id', p_profile_id));
    end if;
end;
$$;

revoke all on function public.hms_admin_patient_role_profiles(uuid) from public, anon, authenticated;
revoke all on function public.hms_admin_assign_patient_role(uuid, uuid) from public, anon, authenticated;
grant execute on function public.hms_admin_patient_role_profiles(uuid) to authenticated;
grant execute on function public.hms_admin_assign_patient_role(uuid, uuid) to authenticated;

notify pgrst, 'reload schema';
commit;
