-- Run once after database/001 through database/010.
-- Keep UUID primary keys and foreign keys unchanged; replace only human-facing codes.
begin;

lock table public.user_accounts, public.patients, public.doctors, public.receptionists
    in access exclusive mode;

alter table public.user_accounts add column if not exists account_code text;
create unique index if not exists hms_user_accounts_account_code_key
    on public.user_accounts(account_code) where account_code is not null;

create sequence if not exists public.hms_patient_code_seq as bigint minvalue 1 start with 1;
create sequence if not exists public.hms_doctor_code_seq as bigint minvalue 1 start with 1;
create sequence if not exists public.hms_receptionist_code_seq as bigint minvalue 1 start with 1;
create sequence if not exists public.hms_admin_code_seq as bigint minvalue 1 start with 1;

-- Normalize legacy values once. The installed triggers mark this migration as
-- applied, so a later run will not renumber codes issued since then.
do $$
declare
    v_applied boolean;
    v_patient_required boolean;
    v_doctor_required boolean;
    v_receptionist_required boolean;
begin
    select count(*) = 4 into v_applied
    from pg_catalog.pg_trigger
    where tgenabled = 'O' and (
        (tgrelid='public.patients'::regclass and tgname='hms_patients_assign_code') or
        (tgrelid='public.doctors'::regclass and tgname='hms_doctors_assign_code') or
        (tgrelid='public.receptionists'::regclass and tgname='hms_receptionists_assign_code') or
        (tgrelid='public.user_accounts'::regclass and tgname='hms_user_accounts_assign_code')
    );

    if not coalesce(v_applied,false) then
        drop trigger if exists hms_patients_assign_code on public.patients;
        drop trigger if exists hms_doctors_assign_code on public.doctors;
        drop trigger if exists hms_receptionists_assign_code on public.receptionists;
        drop trigger if exists hms_user_accounts_assign_code on public.user_accounts;

        select attnotnull into v_patient_required from pg_catalog.pg_attribute
        where attrelid='public.patients'::regclass and attname='patient_code' and not attisdropped;
        select attnotnull into v_doctor_required from pg_catalog.pg_attribute
        where attrelid='public.doctors'::regclass and attname='doctor_code' and not attisdropped;
        select attnotnull into v_receptionist_required from pg_catalog.pg_attribute
        where attrelid='public.receptionists'::regclass and attname='employee_code' and not attisdropped;

        if v_patient_required then alter table public.patients alter column patient_code drop not null; end if;
        update public.patients set patient_code = null;
        with numbered as (
            select id, row_number() over (order by id) as n from public.patients
        )
        update public.patients p
        set patient_code = 'BN' || case when numbered.n < 1000 then lpad(numbered.n::text, 3, '0') else numbered.n::text end
        from numbered where numbered.id = p.id;
        if v_patient_required then alter table public.patients alter column patient_code set not null; end if;

        if v_doctor_required then alter table public.doctors alter column doctor_code drop not null; end if;
        update public.doctors set doctor_code = null;
        with numbered as (
            select id, row_number() over (order by id) as n from public.doctors
        )
        update public.doctors d
        set doctor_code = 'BS' || case when numbered.n < 1000 then lpad(numbered.n::text, 3, '0') else numbered.n::text end
        from numbered where numbered.id = d.id;
        if v_doctor_required then alter table public.doctors alter column doctor_code set not null; end if;

        if v_receptionist_required then alter table public.receptionists alter column employee_code drop not null; end if;
        update public.receptionists set employee_code = null;
        with numbered as (
            select id, row_number() over (order by id) as n from public.receptionists
        )
        update public.receptionists r
        set employee_code = 'LT' || case when numbered.n < 1000 then lpad(numbered.n::text, 3, '0') else numbered.n::text end
        from numbered where numbered.id = r.id;
        if v_receptionist_required then alter table public.receptionists alter column employee_code set not null; end if;

    update public.user_accounts set account_code = null where role <> 'admin';
        update public.user_accounts set account_code = null where role = 'admin';
        with numbered as (
            select id, row_number() over (order by id) as n
            from public.user_accounts where role = 'admin'
        )
        update public.user_accounts a
        set account_code = 'QL' || case when numbered.n < 1000 then lpad(numbered.n::text, 3, '0') else numbered.n::text end
        from numbered where numbered.id = a.id;
    end if;
end;
$$;

select pg_catalog.setval('public.hms_patient_code_seq', coalesce(max(substring(patient_code from 3)::bigint), 1), count(*) > 0)
from public.patients where patient_code ~ '^BN[0-9]+$';
select pg_catalog.setval('public.hms_doctor_code_seq', coalesce(max(substring(doctor_code from 3)::bigint), 1), count(*) > 0)
from public.doctors where doctor_code ~ '^BS[0-9]+$';
select pg_catalog.setval('public.hms_receptionist_code_seq', coalesce(max(substring(employee_code from 3)::bigint), 1), count(*) > 0)
from public.receptionists where employee_code ~ '^LT[0-9]+$';
select pg_catalog.setval('public.hms_admin_code_seq', coalesce(max(substring(account_code from 3)::bigint), 1), count(*) > 0)
from public.user_accounts where role = 'admin' and account_code ~ '^QL[0-9]+$';

revoke all on sequence public.hms_patient_code_seq, public.hms_doctor_code_seq,
    public.hms_receptionist_code_seq, public.hms_admin_code_seq from public, anon, authenticated;

create or replace function public.hms_next_patient_code()
returns text language plpgsql volatile security definer set search_path = '' as $$
declare v_number bigint := pg_catalog.nextval('public.hms_patient_code_seq'::regclass);
begin
    return 'BN' || case when v_number < 1000 then lpad(v_number::text, 3, '0') else v_number::text end;
end;
$$;

create or replace function public.hms_next_doctor_code()
returns text language plpgsql volatile security definer set search_path = '' as $$
declare v_number bigint := pg_catalog.nextval('public.hms_doctor_code_seq'::regclass);
begin
    return 'BS' || case when v_number < 1000 then lpad(v_number::text, 3, '0') else v_number::text end;
end;
$$;

create or replace function public.hms_next_receptionist_code()
returns text language plpgsql volatile security definer set search_path = '' as $$
declare v_number bigint := pg_catalog.nextval('public.hms_receptionist_code_seq'::regclass);
begin
    return 'LT' || case when v_number < 1000 then lpad(v_number::text, 3, '0') else v_number::text end;
end;
$$;

create or replace function public.hms_next_admin_code()
returns text language plpgsql volatile security definer set search_path = '' as $$
declare v_number bigint := pg_catalog.nextval('public.hms_admin_code_seq'::regclass);
begin
    return 'QL' || case when v_number < 1000 then lpad(v_number::text, 3, '0') else v_number::text end;
end;
$$;

create or replace function public.hms_assign_patient_code()
returns trigger language plpgsql security definer set search_path = '' as $$
begin
    if tg_op = 'INSERT' then
        new.patient_code := public.hms_next_patient_code();
    elsif new.patient_code is distinct from old.patient_code then
        new.patient_code := old.patient_code;
    end if;
    return new;
end;
$$;

create or replace function public.hms_assign_doctor_code()
returns trigger language plpgsql security definer set search_path = '' as $$
begin
    if tg_op = 'INSERT' then
        new.doctor_code := public.hms_next_doctor_code();
    elsif new.doctor_code is distinct from old.doctor_code then
        new.doctor_code := old.doctor_code;
    end if;
    return new;
end;
$$;

create or replace function public.hms_assign_receptionist_code()
returns trigger language plpgsql security definer set search_path = '' as $$
begin
    if tg_op = 'INSERT' then
        new.employee_code := public.hms_next_receptionist_code();
    elsif new.employee_code is distinct from old.employee_code then
        new.employee_code := old.employee_code;
    end if;
    return new;
end;
$$;

create or replace function public.hms_assign_account_code()
returns trigger language plpgsql security definer set search_path = '' as $$
begin
    if new.role = 'admin' then
        if tg_op = 'INSERT' then
            new.account_code := public.hms_next_admin_code();
        elsif old.role is distinct from 'admin' or new.account_code is null then
            new.account_code := public.hms_next_admin_code();
        elsif new.account_code is distinct from old.account_code then
            new.account_code := old.account_code;
        end if;
    else
        new.account_code := null;
    end if;
    return new;
end;
$$;

revoke all on function public.hms_next_patient_code(), public.hms_next_doctor_code(),
    public.hms_next_receptionist_code(), public.hms_next_admin_code(),
    public.hms_assign_patient_code(), public.hms_assign_doctor_code(),
    public.hms_assign_receptionist_code(), public.hms_assign_account_code()
    from public, anon, authenticated;

drop trigger if exists hms_patients_assign_code on public.patients;
create trigger hms_patients_assign_code before insert or update on public.patients
    for each row execute function public.hms_assign_patient_code();
drop trigger if exists hms_doctors_assign_code on public.doctors;
create trigger hms_doctors_assign_code before insert or update on public.doctors
    for each row execute function public.hms_assign_doctor_code();
drop trigger if exists hms_receptionists_assign_code on public.receptionists;
create trigger hms_receptionists_assign_code before insert or update on public.receptionists
    for each row execute function public.hms_assign_receptionist_code();
drop trigger if exists hms_user_accounts_assign_code on public.user_accounts;
create trigger hms_user_accounts_assign_code before insert or update on public.user_accounts
    for each row execute function public.hms_assign_account_code();

-- Report the admin code as part of the account listing. PostgREST derives its schema from this row type.
drop function if exists public.hms_admin_accounts(text);
create function public.hms_admin_accounts(p_query text default '')
returns table(id uuid,account_code text,email text,role text,is_locked boolean,created_at timestamptz,full_name text)
language plpgsql stable security definer set search_path = '' as $$
declare v_query text := lower(btrim(coalesce(p_query,'')));
begin
    perform public.hms_admin_require_user();
    return query
    select a.id,coalesce(a.account_code,p.patient_code,d.doctor_code,r.employee_code),u.email::text,a.role,a.is_locked,u.created_at,
        coalesce(p.full_name,d.full_name,r.full_name) as full_name
    from public.user_accounts a
    join auth.users u on u.id = a.id
    left join public.patients p on p.user_id = a.id
    left join public.doctors d on d.user_id = a.id
    left join public.receptionists r on r.user_id = a.id
    where v_query = '' or lower(concat_ws(' ',a.account_code,p.patient_code,d.doctor_code,r.employee_code,u.email,a.id::text,p.full_name,d.full_name,r.full_name)) like '%' || v_query || '%'
    order by u.created_at desc nulls last,a.id;
end;
$$;
revoke all on function public.hms_admin_accounts(text) from public, anon, authenticated;
grant execute on function public.hms_admin_accounts(text) to authenticated;

-- Code fields are generated by the table triggers. Edits preserve existing codes.
create or replace function public.hms_admin_save_doctor(p_id uuid,p_code text,p_full_name text,p_specialty text,p_phone text,p_email text default null)
returns setof public.doctors language plpgsql security definer set search_path = '' as $$
declare v_actor uuid := public.hms_admin_require_user(); v_row public.doctors;
begin
    if coalesce(btrim(p_full_name),'') = '' or coalesce(btrim(p_specialty),'') = '' or coalesce(btrim(p_phone),'') = '' then
        raise exception 'HMS: Họ tên, chuyên khoa và số điện thoại là bắt buộc.';
    end if;
    if p_id is null then
        insert into public.doctors(doctor_code,full_name,specialty,phone,email)
        values(null,btrim(p_full_name),btrim(p_specialty),btrim(p_phone),nullif(btrim(coalesce(p_email,'')),'')) returning * into v_row;
    else
        update public.doctors set full_name=btrim(p_full_name),specialty=btrim(p_specialty),phone=btrim(p_phone),
            email=nullif(btrim(coalesce(p_email,'')),'') where id=p_id returning * into v_row;
        if not found then raise exception 'HMS: Không tìm thấy hồ sơ bác sĩ.'; end if;
    end if;
    insert into public.audit_logs(changed_by,action,details)
    values(v_actor,case when p_id is null then 'admin_doctor_created' else 'admin_doctor_updated' end,
        jsonb_build_object('doctor_id',v_row.id,'doctor_code',v_row.doctor_code));
    return next v_row;
end;
$$;

create or replace function public.hms_admin_save_receptionist(p_id uuid,p_code text,p_full_name text,p_phone text,p_email text default null,p_work_shift text default null)
returns setof public.receptionists language plpgsql security definer set search_path = '' as $$
declare v_actor uuid := public.hms_admin_require_user(); v_row public.receptionists;
begin
    if coalesce(btrim(p_full_name),'') = '' or coalesce(btrim(p_phone),'') = '' then
        raise exception 'HMS: Họ tên và số điện thoại là bắt buộc.';
    end if;
    if p_id is null then
        insert into public.receptionists(employee_code,full_name,phone,email,work_shift)
        values(null,btrim(p_full_name),btrim(p_phone),nullif(btrim(coalesce(p_email,'')),''),nullif(btrim(coalesce(p_work_shift,'')),'')) returning * into v_row;
    else
        update public.receptionists set full_name=btrim(p_full_name),phone=btrim(p_phone),
            email=nullif(btrim(coalesce(p_email,'')),''),work_shift=nullif(btrim(coalesce(p_work_shift,'')),'')
        where id=p_id returning * into v_row;
        if not found then raise exception 'HMS: Không tìm thấy hồ sơ lễ tân.'; end if;
    end if;
    insert into public.audit_logs(changed_by,action,details)
    values(v_actor,case when p_id is null then 'admin_receptionist_created' else 'admin_receptionist_updated' end,
        jsonb_build_object('receptionist_id',v_row.id,'employee_code',v_row.employee_code));
    return next v_row;
end;
$$;

-- Recreate staff provisioning so the code is optional in Auth metadata and assigned by the table trigger.
create or replace function public.hms_admin_creation_ready()
returns boolean language sql stable security definer set search_path = '' as $$
    select exists (
        select 1 from pg_catalog.pg_trigger
        where tgrelid = 'auth.users'::regclass and tgname = 'hms_auth_user_staff'
            and not tgisinternal and tgenabled = 'O' and (tgtype & 4) = 4
    ) and exists (
        select 1 from pg_catalog.pg_trigger
        where tgrelid = 'auth.users'::regclass and tgname = 'hms_auth_user_staff_metadata'
            and not tgisinternal and tgenabled = 'O' and (tgtype & 16) = 16
    ) and exists (select 1 from pg_catalog.pg_trigger where tgrelid='public.doctors'::regclass and tgname='hms_doctors_assign_code' and tgenabled='O')
      and exists (select 1 from pg_catalog.pg_trigger where tgrelid='public.receptionists'::regclass and tgname='hms_receptionists_assign_code' and tgenabled='O')
      and exists (select 1 from pg_catalog.pg_trigger where tgrelid='public.patients'::regclass and tgname='hms_patients_assign_code' and tgenabled='O')
      and exists (select 1 from pg_catalog.pg_trigger where tgrelid='public.user_accounts'::regclass and tgname='hms_user_accounts_assign_code' and tgenabled='O');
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
    if v_meta is null then return new; end if;
    if tg_op = 'UPDATE' and old.raw_app_meta_data->'hms_staff' is not null then return new; end if;
    v_actor := (v_meta->>'created_by')::uuid;
    v_role := v_meta->>'role';
    v_code := btrim(coalesce(v_meta->>'code',''));
    v_name := btrim(coalesce(v_meta->>'full_name',''));
    v_phone := regexp_replace(coalesce(v_meta->>'phone',''),'[[:space:]().-]','','g');
    v_specialty := btrim(coalesce(v_meta->>'specialty',''));
    v_shift := btrim(coalesce(v_meta->>'work_shift',''));

    perform pg_advisory_xact_lock(728041506);
    perform 1 from public.user_accounts where id=v_actor and role='admin' and not is_locked for share;
    if not found then raise exception 'HMS: Tài khoản quản trị không còn quyền tạo nhân viên.'; end if;
    if v_role is null or v_role not in ('doctor','receptionist') then raise exception 'HMS: Vai trò nhân viên không hợp lệ.'; end if;
    if length(v_name) not between 2 and 150 or v_phone !~ '^(0[0-9]{9,10}|\+84[0-9]{9,10})$' then
        raise exception 'HMS: Họ tên hoặc số điện thoại không hợp lệ.';
    end if;
    if v_role='doctor' and length(v_specialty) not between 2 and 120 then raise exception 'HMS: Chuyên khoa không hợp lệ.'; end if;
    if length(v_shift)>100 then raise exception 'HMS: Ca làm việc tối đa 100 ký tự.'; end if;
    if exists(select 1 from public.patients where user_id=new.id) then raise exception 'HMS: Tài khoản nhân viên không được gắn với hồ sơ bệnh nhân.'; end if;

    update public.user_accounts set role=v_role,is_locked=false where id=new.id;
    if not found then raise exception 'HMS: Chưa cài trigger tạo tài khoản của module 001-003.'; end if;
    if v_role='doctor' then
        insert into public.doctors(user_id,doctor_code,full_name,specialty,phone,email)
        values(new.id,nullif(v_code,''),v_name,v_specialty,v_phone,new.email) returning doctor_code into v_code;
    else
        insert into public.receptionists(user_id,employee_code,full_name,phone,email,work_shift)
        values(new.id,nullif(v_code,''),v_name,v_phone,new.email,nullif(v_shift,'')) returning employee_code into v_code;
    end if;
    insert into public.audit_logs(changed_by,action,details)
    values(v_actor,'admin_account_created',jsonb_build_object('account_id',new.id,'role',v_role,'code',v_code));
    return new;
end;
$$;
revoke all on function public.hms_admin_provision_staff() from public, anon, authenticated;

-- Staff role assignment also accepts an empty code; existing profile codes stay unchanged.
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
        if p_role='doctor' then update public.doctors set user_id=p_id where id=v_profile;
        else update public.receptionists set user_id=p_id where id=v_profile; end if;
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
        if p_role='doctor' then select doctor_code into v_code from public.doctors where id=v_profile;
        else select employee_code into v_code from public.receptionists where id=v_profile; end if;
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

revoke all on function public.hms_admin_save_doctor(uuid,text,text,text,text,text) from public, anon, authenticated;
revoke all on function public.hms_admin_save_receptionist(uuid,text,text,text,text,text) from public, anon, authenticated;
grant execute on function public.hms_admin_save_doctor(uuid,text,text,text,text,text) to authenticated;
grant execute on function public.hms_admin_save_receptionist(uuid,text,text,text,text,text) to authenticated;

notify pgrst, 'reload schema';
commit;
