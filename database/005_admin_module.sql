-- Admin module for the existing eight-table Hospital Database.
-- Run in Supabase SQL Editor with a database administrator account after 001-004.
begin;

create or replace function public.hms_admin_require_user()
returns uuid language plpgsql stable security definer set search_path = '' as $$
declare v_user uuid := auth.uid();
begin
 if v_user is null or not exists(select 1 from public.user_accounts a where a.id=v_user and a.role='admin' and not a.is_locked) then
  raise exception 'HMS: Tài khoản không có quyền quản trị hoặc đang bị khóa.';
 end if;
 return v_user;
end;
$$;
revoke all on function public.hms_admin_require_user() from public,anon,authenticated;

create or replace function public.hms_admin_overview()
returns table(account_count bigint,patient_count bigint,doctor_count bigint,receptionist_count bigint,appointment_count bigint,pending_count bigint)
language plpgsql stable security definer set search_path = '' as $$
begin
 perform public.hms_admin_require_user();
 return query select
  (select count(*) from public.user_accounts),
  (select count(*) from public.patients),
  (select count(*) from public.doctors),
  (select count(*) from public.receptionists),
  (select count(*) from public.appointments),
  (select count(*) from public.appointments where status='pending');
end;
$$;

create or replace function public.hms_admin_accounts(p_query text default '')
returns table(id uuid,email text,role text,is_locked boolean,created_at timestamptz,full_name text)
language plpgsql stable security definer set search_path = '' as $$
declare v_query text := lower(btrim(coalesce(p_query,'')));
begin
 perform public.hms_admin_require_user();
 return query
 select a.id,u.email::text,a.role,a.is_locked,u.created_at,
  coalesce(p.full_name,d.full_name,r.full_name) as full_name
 from public.user_accounts a join auth.users u on u.id=a.id
 left join public.patients p on p.user_id=a.id
 left join public.doctors d on d.user_id=a.id
 left join public.receptionists r on r.user_id=a.id
 where v_query='' or lower(concat_ws(' ',u.email,a.id::text,p.full_name,d.full_name,r.full_name)) like '%'||v_query||'%'
 order by u.created_at desc nulls last,a.id;
end;
$$;

create or replace function public.hms_admin_update_account(p_id uuid,p_role text,p_is_locked boolean)
returns table(id uuid,email text,role text,is_locked boolean,created_at timestamptz,full_name text)
language plpgsql security definer set search_path = '' as $$
declare v_actor uuid := public.hms_admin_require_user(); v_old public.user_accounts;
begin
 if p_id is null or p_role is null or p_role not in ('patient','doctor','receptionist','admin') or p_is_locked is null then raise exception 'HMS: Thông tin tài khoản không hợp lệ.'; end if;
 perform pg_advisory_xact_lock(728041506);
 if p_id=v_actor then raise exception 'HMS: Không thể thay đổi vai trò hoặc khóa tài khoản admin đang đăng nhập.'; end if;
 select * into v_old from public.user_accounts where user_accounts.id=p_id for update;
 if not found then raise exception 'HMS: Không tìm thấy tài khoản.'; end if;
 if p_role='patient' and not exists(select 1 from public.patients where user_id=p_id) then raise exception 'HMS: Hãy liên kết tài khoản với hồ sơ bệnh nhân trước khi gán vai trò.'; end if;
 if p_role='doctor' and not exists(select 1 from public.doctors where user_id=p_id) then raise exception 'HMS: Hãy liên kết tài khoản với hồ sơ bác sĩ trước khi gán vai trò.'; end if;
 if p_role='receptionist' and not exists(select 1 from public.receptionists where user_id=p_id) then raise exception 'HMS: Hãy liên kết tài khoản với hồ sơ lễ tân trước khi gán vai trò.'; end if;
 if p_role='admin' and (exists(select 1 from public.patients where user_id=p_id) or exists(select 1 from public.doctors where user_id=p_id) or exists(select 1 from public.receptionists where user_id=p_id)) then raise exception 'HMS: Tài khoản đang gắn với hồ sơ nghiệp vụ. Gỡ liên kết hồ sơ trước khi gán admin.'; end if;
 if v_old.role='admin' and not v_old.is_locked and (p_role<>'admin' or p_is_locked) and (select count(*) from public.user_accounts where role='admin' and not is_locked)<=1 then raise exception 'HMS: Không thể khóa hoặc hạ quyền admin cuối cùng.'; end if;
 update public.user_accounts set role=p_role,is_locked=p_is_locked where user_accounts.id=p_id;
 insert into public.audit_logs(changed_by,action,details) values(v_actor,'admin_account_updated',jsonb_build_object('account_id',p_id,'old_role',v_old.role,'new_role',p_role,'old_is_locked',v_old.is_locked,'new_is_locked',p_is_locked));
 return query select a.id,u.email::text,a.role,a.is_locked,u.created_at,coalesce(p.full_name,d.full_name,r.full_name)
 from public.user_accounts a join auth.users u on u.id=a.id left join public.patients p on p.user_id=a.id left join public.doctors d on d.user_id=a.id left join public.receptionists r on r.user_id=a.id where a.id=p_id;
end;
$$;

create or replace function public.hms_admin_doctors(p_query text default '',p_specialty text default '')
returns table(id uuid,doctor_code text,full_name text,specialty text,phone text,email text,user_id uuid)
language plpgsql stable security definer set search_path = '' as $$
declare v_query text:=lower(btrim(coalesce(p_query,''))); v_specialty text:=btrim(coalesce(p_specialty,''));
begin
 perform public.hms_admin_require_user();
 return query select d.id,d.doctor_code,d.full_name,d.specialty,d.phone,d.email,d.user_id from public.doctors d
 where (v_query='' or lower(concat_ws(' ',d.doctor_code,d.full_name,d.specialty,d.phone,d.email)) like '%'||v_query||'%')
 and (v_specialty='' or d.specialty=v_specialty) order by d.full_name;
end;
$$;

create or replace function public.hms_admin_save_doctor(p_id uuid,p_code text,p_full_name text,p_specialty text,p_phone text,p_email text default null)
returns setof public.doctors language plpgsql security definer set search_path = '' as $$
declare v_actor uuid:=public.hms_admin_require_user(); v_row public.doctors;
begin
 if coalesce(btrim(p_code),'')='' or coalesce(btrim(p_full_name),'')='' or coalesce(btrim(p_specialty),'')='' or coalesce(btrim(p_phone),'')='' then raise exception 'HMS: Mã bác sĩ, họ tên, chuyên khoa và số điện thoại là bắt buộc.'; end if;
 if p_id is null then
  insert into public.doctors(doctor_code,full_name,specialty,phone,email) values(btrim(p_code),btrim(p_full_name),btrim(p_specialty),btrim(p_phone),nullif(btrim(coalesce(p_email,'')),'')) returning * into v_row;
 else
  update public.doctors set doctor_code=btrim(p_code),full_name=btrim(p_full_name),specialty=btrim(p_specialty),phone=btrim(p_phone),email=nullif(btrim(coalesce(p_email,'')),'') where id=p_id returning * into v_row;
  if not found then raise exception 'HMS: Không tìm thấy hồ sơ bác sĩ.'; end if;
 end if;
 insert into public.audit_logs(changed_by,action,details) values(v_actor,case when p_id is null then 'admin_doctor_created' else 'admin_doctor_updated' end,jsonb_build_object('doctor_id',v_row.id,'doctor_code',v_row.doctor_code));
 return next v_row;
end;
$$;

create or replace function public.hms_admin_delete_doctor(p_id uuid)
returns setof public.doctors language plpgsql security definer set search_path = '' as $$
declare v_actor uuid:=public.hms_admin_require_user(); v_row public.doctors;
begin
 select * into v_row from public.doctors where id=p_id for update;
 if not found then raise exception 'HMS: Không tìm thấy hồ sơ bác sĩ.'; end if;
 if v_row.user_id is not null or exists(select 1 from public.appointments where doctor_id=p_id) or exists(select 1 from public.doctor_schedules where doctor_id=p_id) then raise exception 'HMS: Không thể xóa bác sĩ đã liên kết tài khoản, lịch làm việc hoặc lịch khám.'; end if;
 delete from public.doctors where id=p_id;
 insert into public.audit_logs(changed_by,action,details) values(v_actor,'admin_doctor_deleted',jsonb_build_object('doctor_id',p_id,'doctor_code',v_row.doctor_code));
 return next v_row;
end;
$$;

create or replace function public.hms_admin_receptionists(p_query text default '')
returns table(id uuid,employee_code text,full_name text,phone text,email text,work_shift text,user_id uuid)
language plpgsql stable security definer set search_path = '' as $$
declare v_query text:=lower(btrim(coalesce(p_query,'')));
begin
 perform public.hms_admin_require_user();
 return query select r.id,r.employee_code,r.full_name,r.phone,r.email,r.work_shift,r.user_id from public.receptionists r
 where v_query='' or lower(concat_ws(' ',r.employee_code,r.full_name,r.phone,r.email,r.work_shift)) like '%'||v_query||'%' order by r.full_name;
end;
$$;

create or replace function public.hms_admin_save_receptionist(p_id uuid,p_code text,p_full_name text,p_phone text,p_email text default null,p_work_shift text default null)
returns setof public.receptionists language plpgsql security definer set search_path = '' as $$
declare v_actor uuid:=public.hms_admin_require_user(); v_row public.receptionists;
begin
 if coalesce(btrim(p_code),'')='' or coalesce(btrim(p_full_name),'')='' or coalesce(btrim(p_phone),'')='' then raise exception 'HMS: Mã nhân viên, họ tên và số điện thoại là bắt buộc.'; end if;
 if p_id is null then
  insert into public.receptionists(employee_code,full_name,phone,email,work_shift) values(btrim(p_code),btrim(p_full_name),btrim(p_phone),nullif(btrim(coalesce(p_email,'')),''),nullif(btrim(coalesce(p_work_shift,'')),'')) returning * into v_row;
 else
  update public.receptionists set employee_code=btrim(p_code),full_name=btrim(p_full_name),phone=btrim(p_phone),email=nullif(btrim(coalesce(p_email,'')),''),work_shift=nullif(btrim(coalesce(p_work_shift,'')),'') where id=p_id returning * into v_row;
  if not found then raise exception 'HMS: Không tìm thấy hồ sơ lễ tân.'; end if;
 end if;
 insert into public.audit_logs(changed_by,action,details) values(v_actor,case when p_id is null then 'admin_receptionist_created' else 'admin_receptionist_updated' end,jsonb_build_object('receptionist_id',v_row.id,'employee_code',v_row.employee_code));
 return next v_row;
end;
$$;

create or replace function public.hms_admin_delete_receptionist(p_id uuid)
returns setof public.receptionists language plpgsql security definer set search_path = '' as $$
declare v_actor uuid:=public.hms_admin_require_user(); v_row public.receptionists;
begin
 select * into v_row from public.receptionists where id=p_id for update;
 if not found then raise exception 'HMS: Không tìm thấy hồ sơ lễ tân.'; end if;
 if v_row.user_id is not null or exists(select 1 from public.appointments where confirmed_by=p_id) then raise exception 'HMS: Không thể xóa lễ tân đã liên kết tài khoản hoặc xác nhận lịch khám.'; end if;
 delete from public.receptionists where id=p_id;
 insert into public.audit_logs(changed_by,action,details) values(v_actor,'admin_receptionist_deleted',jsonb_build_object('receptionist_id',p_id,'employee_code',v_row.employee_code));
 return next v_row;
end;
$$;
revoke all on function public.hms_admin_overview() from public,anon,authenticated;
revoke all on function public.hms_admin_accounts(text) from public,anon,authenticated;
revoke all on function public.hms_admin_update_account(uuid,text,boolean) from public,anon,authenticated;
grant execute on function public.hms_admin_overview() to authenticated;
grant execute on function public.hms_admin_accounts(text) to authenticated;
grant execute on function public.hms_admin_update_account(uuid,text,boolean) to authenticated;
revoke all on function public.hms_admin_doctors(text,text) from public,anon,authenticated;
revoke all on function public.hms_admin_save_doctor(uuid,text,text,text,text,text) from public,anon,authenticated;
revoke all on function public.hms_admin_delete_doctor(uuid) from public,anon,authenticated;
revoke all on function public.hms_admin_receptionists(text) from public,anon,authenticated;
revoke all on function public.hms_admin_save_receptionist(uuid,text,text,text,text,text) from public,anon,authenticated;
revoke all on function public.hms_admin_delete_receptionist(uuid) from public,anon,authenticated;
grant execute on function public.hms_admin_doctors(text,text) to authenticated;
grant execute on function public.hms_admin_save_doctor(uuid,text,text,text,text,text) to authenticated;
grant execute on function public.hms_admin_delete_doctor(uuid) to authenticated;
grant execute on function public.hms_admin_receptionists(text) to authenticated;
grant execute on function public.hms_admin_save_receptionist(uuid,text,text,text,text,text) to authenticated;
grant execute on function public.hms_admin_delete_receptionist(uuid) to authenticated;
notify pgrst,'reload schema';
commit;
