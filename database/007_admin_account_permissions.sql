-- Run after 005. Fix ambiguous columns and provide independent role/lock operations.
begin;

create or replace function public.hms_admin_update_account(p_id uuid,p_role text,p_is_locked boolean)
returns table(id uuid,email text,role text,is_locked boolean,created_at timestamptz,full_name text)
language plpgsql security definer set search_path = '' as $$
declare v_actor uuid; v_old public.user_accounts;
begin
 if p_id is null or p_role is null or p_role not in ('patient','doctor','receptionist','admin')
    or p_is_locked is null then
  raise exception 'HMS: Thông tin tài khoản không hợp lệ.';
 end if;
 perform pg_advisory_xact_lock(728041506);
 v_actor := auth.uid();
 perform 1 from public.user_accounts a
 where a.id = v_actor and a.role = 'admin' and not a.is_locked for share;
 if not found then raise exception 'HMS: Tài khoản không có quyền quản trị hoặc đang bị khóa.'; end if;
 if p_id = v_actor then
  raise exception 'HMS: Không thể thay đổi vai trò hoặc khóa tài khoản admin đang đăng nhập.';
 end if;
 select a.* into v_old from public.user_accounts a where a.id = p_id for update;
 if not found then raise exception 'HMS: Không tìm thấy tài khoản.'; end if;

 -- Changing only the lock state must also work for legacy accounts missing profiles.
 if v_old.role is distinct from p_role then
  if p_role = 'patient' and not exists(select 1 from public.patients p where p.user_id = p_id) then
   raise exception 'HMS: Hãy liên kết tài khoản với hồ sơ bệnh nhân trước khi gán vai trò.';
  end if;
  if p_role = 'doctor' and not exists(select 1 from public.doctors d where d.user_id = p_id) then
   raise exception 'HMS: Hãy liên kết tài khoản với hồ sơ bác sĩ trước khi gán vai trò.';
  end if;
  if p_role = 'receptionist' and not exists(select 1 from public.receptionists r where r.user_id = p_id) then
   raise exception 'HMS: Hãy liên kết tài khoản với hồ sơ lễ tân trước khi gán vai trò.';
  end if;
  if p_role = 'admin' and (
   exists(select 1 from public.patients p where p.user_id = p_id)
   or exists(select 1 from public.doctors d where d.user_id = p_id)
   or exists(select 1 from public.receptionists r where r.user_id = p_id)) then
   raise exception 'HMS: Tài khoản đang gắn với hồ sơ nghiệp vụ. Gỡ liên kết hồ sơ trước khi gán admin.';
  end if;
 end if;
 if v_old.role = 'admin' and not v_old.is_locked and (p_role <> 'admin' or p_is_locked)
    and (select count(*) from public.user_accounts a where a.role = 'admin' and not a.is_locked) <= 1 then
  raise exception 'HMS: Không thể khóa hoặc hạ quyền admin cuối cùng.';
 end if;
 if v_old.role is distinct from p_role or v_old.is_locked is distinct from p_is_locked then
  update public.user_accounts a set role = p_role, is_locked = p_is_locked where a.id = p_id;
  insert into public.audit_logs(changed_by,action,details)
  values(v_actor,'admin_account_updated',jsonb_build_object(
   'account_id',p_id,'old_role',v_old.role,'new_role',p_role,
   'old_is_locked',v_old.is_locked,'new_is_locked',p_is_locked));
 end if;
 return query
 select a.id,u.email::text,a.role,a.is_locked,u.created_at,coalesce(p.full_name,d.full_name,r.full_name)
 from public.user_accounts a join auth.users u on u.id = a.id
 left join public.patients p on p.user_id = a.id
 left join public.doctors d on d.user_id = a.id
 left join public.receptionists r on r.user_id = a.id
 where a.id = p_id;
end;
$$;

create or replace function public.hms_admin_set_account_role(p_id uuid,p_role text)
returns table(id uuid,email text,role text,is_locked boolean,created_at timestamptz,full_name text)
language plpgsql security definer set search_path = '' as $$
declare v_locked boolean;
begin
 perform pg_advisory_xact_lock(728041506);
 perform public.hms_admin_require_user();
 select a.is_locked into v_locked from public.user_accounts a where a.id = p_id for update;
 if not found then raise exception 'HMS: Không tìm thấy tài khoản.'; end if;
 return query select changed.* from public.hms_admin_update_account(p_id,p_role,v_locked) changed;
end;
$$;

create or replace function public.hms_admin_set_account_lock(p_id uuid,p_is_locked boolean)
returns table(id uuid,email text,role text,is_locked boolean,created_at timestamptz,full_name text)
language plpgsql security definer set search_path = '' as $$
declare v_role text;
begin
 perform pg_advisory_xact_lock(728041506);
 perform public.hms_admin_require_user();
 select a.role into v_role from public.user_accounts a where a.id = p_id for update;
 if not found then raise exception 'HMS: Không tìm thấy tài khoản.'; end if;
 return query select changed.* from public.hms_admin_update_account(p_id,v_role,p_is_locked) changed;
end;
$$;

revoke all on function public.hms_admin_update_account(uuid,text,boolean) from public,anon,authenticated;
revoke all on function public.hms_admin_set_account_role(uuid,text) from public,anon,authenticated;
revoke all on function public.hms_admin_set_account_lock(uuid,boolean) from public,anon,authenticated;
grant execute on function public.hms_admin_update_account(uuid,text,boolean) to authenticated;
grant execute on function public.hms_admin_set_account_role(uuid,text) to authenticated;
grant execute on function public.hms_admin_set_account_lock(uuid,boolean) to authenticated;
notify pgrst,'reload schema';
commit;
