-- Run after 001-005. Auth user, staff profile, role and audit entry commit together.
begin;

create or replace function public.hms_admin_creation_ready()
returns boolean language sql stable security definer set search_path = '' as $$
 select exists (
  select 1 from pg_trigger
  where tgrelid = 'auth.users'::regclass and tgname = 'hms_auth_user_staff'
    and not tgisinternal and tgenabled = 'O' and (tgtype & 4) = 4
 ) and exists (
  select 1 from pg_trigger
  where tgrelid = 'auth.users'::regclass and tgname = 'hms_auth_user_staff_metadata'
    and not tgisinternal and tgenabled = 'O' and (tgtype & 16) = 16
 );
$$;
revoke all on function public.hms_admin_creation_ready() from public, anon, authenticated;
grant execute on function public.hms_admin_creation_ready() to service_role;

create or replace function public.hms_admin_provision_staff()
returns trigger language plpgsql security definer set search_path = '' as $$
declare
 v_meta jsonb := new.raw_app_meta_data->'hms_staff';
 v_actor uuid;
 v_role text;
 v_code text;
 v_name text;
 v_phone text;
 v_specialty text;
 v_shift text;
begin
 -- app_metadata is written by the server Auth Admin API.
 -- user_metadata from public signup cannot request staff privileges.
 if v_meta is null then return new; end if;
 -- createUser can insert the Auth user before it writes app_metadata. Provision
 -- on the metadata update, and do not provision a second time once it was present.
 if tg_op = 'UPDATE' and old.raw_app_meta_data->'hms_staff' is not null then
  return new;
 end if;
 v_actor := (v_meta->>'created_by')::uuid;
 v_role := v_meta->>'role';
 v_code := btrim(coalesce(v_meta->>'code', ''));
 v_name := btrim(coalesce(v_meta->>'full_name', ''));
 v_phone := regexp_replace(coalesce(v_meta->>'phone', ''), '[[:space:]().-]', '', 'g');
 v_specialty := btrim(coalesce(v_meta->>'specialty', ''));
 v_shift := btrim(coalesce(v_meta->>'work_shift', ''));

 perform pg_advisory_xact_lock(728041506);
 perform 1 from public.user_accounts
 where id = v_actor and role = 'admin' and not is_locked for share;
 if not found then raise exception 'HMS: Tài khoản quản trị không còn quyền tạo nhân viên.'; end if;
 if v_role is null or v_role not in ('doctor', 'receptionist') then
  raise exception 'HMS: Vai trò nhân viên không hợp lệ.';
 end if;
 if length(v_code) not between 2 and 30 or length(v_name) not between 2 and 150
    or v_phone !~ '^(0[0-9]{9,10}|\+84[0-9]{9,10})$' then
  raise exception 'HMS: Mã nhân viên, họ tên hoặc số điện thoại không hợp lệ.';
 end if;
 if v_role = 'doctor' and length(v_specialty) not between 2 and 120 then
  raise exception 'HMS: Chuyên khoa không hợp lệ.';
 end if;
 if length(v_shift) > 100 then raise exception 'HMS: Ca làm việc tối đa 100 ký tự.'; end if;
 if exists(select 1 from public.patients where user_id = new.id) then
  raise exception 'HMS: Tài khoản nhân viên không được gắn với hồ sơ bệnh nhân.';
 end if;

 update public.user_accounts set role = v_role, is_locked = false where id = new.id;
 if not found then raise exception 'HMS: Chưa cài trigger tạo tài khoản của module 001-003.'; end if;
 if v_role = 'doctor' then
  insert into public.doctors(user_id, doctor_code, full_name, specialty, phone, email)
  values(new.id, v_code, v_name, v_specialty, v_phone, new.email);
 else
  insert into public.receptionists(user_id, employee_code, full_name, phone, email, work_shift)
  values(new.id, v_code, v_name, v_phone, new.email, nullif(v_shift, ''));
 end if;
 insert into public.audit_logs(changed_by, action, details)
 values(v_actor, 'admin_account_created', jsonb_build_object('account_id', new.id, 'role', v_role, 'code', v_code));
 return new;
end;
$$;
revoke all on function public.hms_admin_provision_staff() from public, anon, authenticated;

create or replace function public.hms_admin_staff_profile_ready(p_user_id uuid, p_role text)
returns boolean language sql stable security definer set search_path = '' as $$
 select exists (
  select 1 from public.user_accounts a
  where a.id = p_user_id and a.role = p_role
 ) and case p_role
  when 'doctor' then exists(select 1 from public.doctors d where d.user_id = p_user_id)
  when 'receptionist' then exists(select 1 from public.receptionists r where r.user_id = p_user_id)
  else false
 end;
$$;
revoke all on function public.hms_admin_staff_profile_ready(uuid, text) from public, anon, authenticated;
grant execute on function public.hms_admin_staff_profile_ready(uuid, text) to service_role;
drop trigger if exists hms_auth_user_staff on auth.users;
-- AFTER triggers of the same event run alphabetically, following hms_auth_user_account.
create trigger hms_auth_user_staff after insert on auth.users
 for each row execute function public.hms_admin_provision_staff();
drop trigger if exists hms_auth_user_staff_metadata on auth.users;
create trigger hms_auth_user_staff_metadata after update of raw_app_meta_data on auth.users
 for each row execute function public.hms_admin_provision_staff();
notify pgrst, 'reload schema';
commit;
