-- Chạy sau 011 và 014. Không thay đổi dữ liệu khi áp dụng migration.
begin;

create or replace function public.hms_receptionist_overview()
returns table(patient_count bigint, pending_count bigint, confirmed_count bigint)
language plpgsql stable security definer set search_path = '' as $$
begin
    perform public.hms_receptionist_require_id();
    return query
    select (select count(*) from public.patients),
           count(*) filter (where a.status = 'pending'),
           count(*) filter (where a.status = 'confirmed')
    from public.appointments a
    where a.status in ('pending', 'confirmed');
end;
$$;
revoke all on function public.hms_receptionist_overview() from public, anon, authenticated;
grant execute on function public.hms_receptionist_overview() to authenticated;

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

create or replace function public.hms_admin_assign_staff_role(
    p_id uuid,p_role text,p_profile_id uuid default null,p_code text default '',
    p_full_name text default '',p_phone text default '',p_specialty text default '',p_work_shift text default '')
returns table(id uuid,email text,role text,is_locked boolean,created_at timestamptz,full_name text)
language plpgsql security definer set search_path = '' as $$
declare
    v_actor uuid := auth.uid();
    v_profile uuid;
    v_owner uuid;
    v_email text;
    v_existing uuid;
    v_code text;
begin
    perform pg_advisory_xact_lock(728041506);
    perform 1 from public.user_accounts a where a.id=v_actor and a.role='admin' and not a.is_locked for share;
    if not found then raise exception 'HMS: Tài khoản không có quyền quản trị hoặc đang bị khóa.'; end if;
    if p_id is null or p_role is null or p_role not in ('doctor','receptionist') then raise exception 'HMS: Thông tin phân quyền nhân viên không hợp lệ.'; end if;
    if p_id=v_actor then raise exception 'HMS: Không thể đổi vai trò của admin đang đăng nhập.'; end if;
    perform 1 from public.user_accounts a where a.id=p_id for update;
    if not found then raise exception 'HMS: Không tìm thấy tài khoản.'; end if;
    select u.email::text into v_email from auth.users u where u.id=p_id;
    if v_email is null then raise exception 'HMS: Không tìm thấy email đăng nhập của tài khoản.'; end if;

    if p_role='doctor' then select d.id into v_existing from public.doctors d where d.user_id=p_id for update;
    else select r.id into v_existing from public.receptionists r where r.user_id=p_id for update; end if;
    if v_existing is not null then
        if p_profile_id is not null and p_profile_id<>v_existing then raise exception 'HMS: Tài khoản đã liên kết hồ sơ khác. Bấm Tải lại hồ sơ.'; end if;
        v_profile:=v_existing;
    elsif p_profile_id is not null then
        if p_role='doctor' then select d.id,d.user_id into v_profile,v_owner from public.doctors d where d.id=p_profile_id for update;
        else select r.id,r.user_id into v_profile,v_owner from public.receptionists r where r.id=p_profile_id for update; end if;
        if not found then raise exception 'HMS: Không tìm thấy hồ sơ đã chọn. Bấm Tải lại hồ sơ.'; end if;
        if v_owner is not null and v_owner<>p_id then raise exception 'HMS: Hồ sơ đã liên kết với tài khoản khác. Chọn hồ sơ khác hoặc tạo hồ sơ mới.'; end if;
        if p_role='doctor' then update public.doctors d set user_id=p_id where d.id=v_profile;
        else update public.receptionists r set user_id=p_id where r.id=v_profile; end if;
    else
        p_full_name:=btrim(coalesce(p_full_name,''));
        p_phone:=regexp_replace(coalesce(p_phone,''),'[[:space:]().-]','','g');
        p_specialty:=btrim(coalesce(p_specialty,''));
        p_work_shift:=btrim(coalesce(p_work_shift,''));
        if length(p_full_name) not between 2 and 150 then raise exception 'HMS: Nhập họ tên hợp lệ.'; end if;
        if p_phone !~ '^(0[0-9]{9,10}|\+84[0-9]{9,10})$' then raise exception 'HMS: Số điện thoại không hợp lệ.'; end if;
        if p_role='doctor' and length(p_specialty) not between 2 and 120 then raise exception 'HMS: Nhập chuyên khoa từ 2 đến 120 ký tự.'; end if;
        if length(p_work_shift)>100 then raise exception 'HMS: Ca làm việc tối đa 100 ký tự.'; end if;
        begin
            if p_role='doctor' then
                insert into public.doctors(user_id,doctor_code,full_name,phone,email,specialty)
                values(p_id,nullif(btrim(coalesce(p_code,'')),''),p_full_name,p_phone,v_email,p_specialty)
                returning doctors.id,doctors.doctor_code into v_profile,v_code;
            else
                insert into public.receptionists(user_id,employee_code,full_name,phone,email,work_shift)
                values(p_id,nullif(btrim(coalesce(p_code,'')),''),p_full_name,p_phone,v_email,nullif(p_work_shift,''))
                returning receptionists.id,receptionists.employee_code into v_profile,v_code;
            end if;
        exception when unique_violation then
            raise exception 'HMS: Số điện thoại hoặc email đã có hồ sơ. Chọn hồ sơ có sẵn hoặc kiểm tra lại thông tin.';
        end;
    end if;
    if v_code is null then
        if p_role='doctor' then select d.doctor_code into v_code from public.doctors d where d.id=v_profile;
        else select r.employee_code into v_code from public.receptionists r where r.id=v_profile; end if;
    end if;
    return query select changed.* from public.hms_admin_set_account_role(p_id,p_role) changed;
    if v_existing is null then
        insert into public.audit_logs(changed_by,action,details)
        values(v_actor,'admin_staff_profile_linked',jsonb_build_object('account_id',p_id,'profile_id',v_profile,'role',p_role,'created',p_profile_id is null,'code',v_code));
    end if;
end;
$$;
revoke all on function public.hms_admin_assign_staff_role(uuid,text,uuid,text,text,text,text,text) from public, anon, authenticated;
grant execute on function public.hms_admin_assign_staff_role(uuid,text,uuid,text,text,text,text,text) to authenticated;

notify pgrst, 'reload schema';
commit;
