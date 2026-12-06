-- Chạy sau khi đã cài module tài khoản và bệnh nhân (001–003).
begin;

create or replace function public.hms_admin_provision_patient()
returns trigger language plpgsql security definer set search_path = '' as $$
declare
    v_meta jsonb := new.raw_app_meta_data->'hms_admin_patient';
    v_actor uuid;
    v_patient public.patients;
begin
    if v_meta is null then return new; end if;
    -- GoTrue có thể bổ sung app_metadata sau INSERT trong cùng transaction.
    if tg_op = 'UPDATE' and old.raw_app_meta_data ? 'hms_admin_patient' then return new; end if;
    if new.raw_app_meta_data ? 'hms_staff' then
        raise exception 'HMS: Yêu cầu tạo tài khoản có nhiều vai trò.';
    end if;

    v_actor := (v_meta->>'created_by')::uuid;
    perform pg_advisory_xact_lock(728041506);
    perform 1 from public.user_accounts
    where id = v_actor and role = 'admin' and is_locked = false for share;
    if not found then raise exception 'HMS: Tài khoản quản trị không còn quyền tạo bệnh nhân.'; end if;

    perform 1 from public.user_accounts where id = new.id and role = 'patient' and is_locked = false;
    if not found then raise exception 'HMS: Tài khoản bệnh nhân chưa được khởi tạo.'; end if;

    -- Tái sử dụng hồ sơ do trigger đăng ký tạo hoặc tạo nếu trigger đó chỉ tạo tài khoản.
    v_patient := public.hms_insert_patient_for_user(new.id);
    insert into public.audit_logs(patient_id, changed_by, action, details)
    values(v_patient.id, v_actor, 'admin_account_created',
           jsonb_build_object('account_id', new.id, 'role', 'patient'));
    return new;
end;
$$;
revoke all on function public.hms_admin_provision_patient() from public, anon, authenticated;

drop trigger if exists hms_auth_user_admin_patient on auth.users;
-- Với INSERT, PostgreSQL chạy hms_auth_user_account trước theo tên trigger.
create trigger hms_auth_user_admin_patient after insert or update of raw_app_meta_data on auth.users
    for each row execute function public.hms_admin_provision_patient();

create or replace function public.hms_admin_patient_creation_ready()
returns boolean language sql stable security definer set search_path = '' as $$
    select to_regprocedure('public.hms_insert_patient_for_user(uuid)') is not null
    and exists (
        select 1 from pg_trigger
        where tgrelid = 'auth.users'::regclass and tgname = 'hms_auth_user_account'
          and tgfoid = to_regprocedure('public.hms_create_user_account()')
          and not tgisinternal and tgenabled in ('O', 'A') and tgtype = 5
    ) and exists (
        select 1 from pg_trigger
        where tgrelid = 'auth.users'::regclass and tgname = 'hms_auth_user_admin_patient'
          and tgfoid = to_regprocedure('public.hms_admin_provision_patient()')
          and not tgisinternal and tgenabled in ('O', 'A') and tgtype = 21
    );
$$;
revoke all on function public.hms_admin_patient_creation_ready() from public, anon, authenticated;
grant execute on function public.hms_admin_patient_creation_ready() to service_role;

create or replace function public.hms_admin_patient_profile_ready(p_user_id uuid)
returns boolean language sql stable security definer set search_path = '' as $$
    select exists (
        select 1 from public.user_accounts a join public.patients p on p.user_id = a.id
        where a.id = p_user_id and a.role = 'patient' and a.is_locked = false
    );
$$;
revoke all on function public.hms_admin_patient_profile_ready(uuid) from public, anon, authenticated;
grant execute on function public.hms_admin_patient_profile_ready(uuid) to service_role;

notify pgrst, 'reload schema';
commit;
