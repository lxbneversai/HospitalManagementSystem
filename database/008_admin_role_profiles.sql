-- Run after 007_admin_account_permissions.sql.
-- Link/create a staff profile and change the account role in one transaction.
begin;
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
begin
 perform pg_advisory_xact_lock(728041506);
 perform 1 from public.user_accounts a
 where a.id = v_actor and a.role = 'admin' and not a.is_locked for share;
 if not found then raise exception 'HMS: Tài khoản không có quyền quản trị hoặc đang bị khóa.'; end if;
 if p_id is null or p_role is null or p_role not in ('doctor','receptionist') then
  raise exception 'HMS: Thông tin phân quyền nhân viên không hợp lệ.';
 end if;
 if p_id = v_actor then raise exception 'HMS: Không thể đổi vai trò của admin đang đăng nhập.'; end if;
 perform 1 from public.user_accounts a where a.id = p_id for update;
 if not found then raise exception 'HMS: Không tìm thấy tài khoản.'; end if;
 select u.email::text into v_email from auth.users u where u.id = p_id;
 if v_email is null then raise exception 'HMS: Không tìm thấy email đăng nhập của tài khoản.'; end if;

 if p_role = 'doctor' then
  select d.id into v_existing from public.doctors d where d.user_id = p_id for update;
 else
  select r.id into v_existing from public.receptionists r where r.user_id = p_id for update;
 end if;
 -- Retry after a lost response must reuse the profile already created for this account.
 if v_existing is not null then
  if p_profile_id is not null and p_profile_id <> v_existing then
   raise exception 'HMS: Tài khoản đã liên kết hồ sơ khác. Bấm Tải lại hồ sơ.';
  end if;
  v_profile := v_existing;
 elsif p_profile_id is not null then
  if p_role = 'doctor' then
   select d.id,d.user_id into v_profile,v_owner from public.doctors d where d.id = p_profile_id for update;
  else
   select r.id,r.user_id into v_profile,v_owner from public.receptionists r where r.id = p_profile_id for update;
  end if;
  if not found then raise exception 'HMS: Không tìm thấy hồ sơ đã chọn. Bấm Tải lại hồ sơ.'; end if;
  if v_owner is not null and v_owner <> p_id then
   raise exception 'HMS: Hồ sơ đã liên kết với tài khoản khác. Chọn hồ sơ khác hoặc tạo hồ sơ mới.';
  end if;
  if p_role = 'doctor' then
   update public.doctors d set user_id = p_id where d.id = v_profile;
  else
   update public.receptionists r set user_id = p_id where r.id = v_profile;
  end if;
 else
  p_code := btrim(coalesce(p_code,''));
  p_full_name := btrim(coalesce(p_full_name,''));
  p_phone := regexp_replace(coalesce(p_phone,''),'[[:space:]().-]','','g');
  p_specialty := btrim(coalesce(p_specialty,''));
  p_work_shift := btrim(coalesce(p_work_shift,''));
  if length(p_code) not between 2 and 30 or length(p_full_name) not between 2 and 150 then
   raise exception 'HMS: Nhập mã nhân viên và họ tên hợp lệ.';
  end if;
  if p_phone !~ '^(0[0-9]{9,10}|\+84[0-9]{9,10})$' then raise exception 'HMS: Số điện thoại không hợp lệ.'; end if;
  if p_role = 'doctor' and length(p_specialty) not between 2 and 120 then
   raise exception 'HMS: Nhập chuyên khoa từ 2 đến 120 ký tự.';
  end if;
  if length(p_work_shift) > 100 then raise exception 'HMS: Ca làm việc tối đa 100 ký tự.'; end if;
  begin
   if p_role = 'doctor' then
    insert into public.doctors(user_id,doctor_code,full_name,phone,email,specialty)
    values(p_id,p_code,p_full_name,p_phone,v_email,p_specialty) returning doctors.id into v_profile;
   else
    insert into public.receptionists(user_id,employee_code,full_name,phone,email,work_shift)
    values(p_id,p_code,p_full_name,p_phone,v_email,nullif(p_work_shift,'')) returning receptionists.id into v_profile;
   end if;
  exception when unique_violation then
   raise exception 'HMS: Mã, số điện thoại hoặc email đã có hồ sơ. Chọn hồ sơ có sẵn hoặc kiểm tra lại thông tin.';
  end;
 end if;
 -- Reuse the shared permission checks and preserve the current lock state.
 return query select changed.* from public.hms_admin_set_account_role(p_id,p_role) changed;
 if v_existing is null then
  insert into public.audit_logs(changed_by,action,details)
  values(v_actor,'admin_staff_profile_linked',jsonb_build_object(
   'account_id',p_id,'profile_id',v_profile,'role',p_role,'created',p_profile_id is null));
 end if;
end;
$$;
revoke all on function public.hms_admin_assign_staff_role(uuid,text,uuid,text,text,text,text,text) from public,anon,authenticated;
grant execute on function public.hms_admin_assign_staff_role(uuid,text,uuid,text,text,text,text,text) to authenticated;
notify pgrst,'reload schema';
commit;
