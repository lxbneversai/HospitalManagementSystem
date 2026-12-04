-- Chạy sau 001_client_access.sql và 002_password_recovery.sql.
-- Yêu cầu 8 bảng theo Hospital_Database_Nhom13.docx đã tồn tại.
-- Không tạo dữ liệu mẫu và không thay đổi dữ liệu khám đã có.
begin;

-- Quy ước chung: giờ Việt Nam; ISO thứ Hai=1 ... Chủ nhật=7; một lượt khám 30 phút.
create or replace function public.hms_slot_minutes()
returns integer language sql immutable set search_path = '' as $$ select 30; $$;

create or replace function public.hms_is_patient_account()
returns boolean language sql stable security definer set search_path = '' as $$
    select exists (select 1 from public.user_accounts where id = auth.uid() and role = 'patient');
$$;

create or replace function public.hms_patient_require_user()
returns uuid language plpgsql stable security definer set search_path = '' as $$
declare v_id uuid := auth.uid();
begin
    if v_id is null then raise exception 'HMS: Vui lòng đăng nhập lại.'; end if;
    if not exists (select 1 from public.user_accounts where id=v_id and role='patient' and not is_locked) then
        raise exception 'HMS: Tài khoản không có quyền Bệnh nhân hoặc đang bị khóa.';
    end if;
    return v_id;
end;
$$;

-- Helper nội bộ: khóa Auth user trước khi tạo để hai yêu cầu không tạo hai hồ sơ.
-- Không tự liên kết hồ sơ lễ tân theo email/điện thoại vì chưa có bước xác minh danh tính.
create or replace function public.hms_insert_patient_for_user(p_user_id uuid)
returns public.patients language plpgsql security definer set search_path = '' as $$
declare v_user auth.users; v_profile public.patients; v_meta jsonb; v_birth date; v_phone text;
begin
    select * into v_user from auth.users where id=p_user_id for update;
    if not found then raise exception 'HMS: Không tìm thấy tài khoản đăng nhập.'; end if;
    select * into v_profile from public.patients where user_id=p_user_id;
    if found then return v_profile; end if;
    v_meta := v_user.raw_user_meta_data;
    if coalesce(btrim(v_meta->>'full_name'),'') = '' or coalesce(v_meta->>'gender','') not in ('Nam','Nữ') then
        raise exception 'HMS: Tài khoản thiếu thông tin đăng ký. Vui lòng liên hệ lễ tân để liên kết hồ sơ.';
    end if;
    begin v_birth := (v_meta->>'date_of_birth')::date;
    exception when invalid_datetime_format or datetime_field_overflow then
        raise exception 'HMS: Ngày sinh trong tài khoản không hợp lệ. Vui lòng liên hệ lễ tân.';
    end;
    if v_birth is null or v_birth > (now() at time zone 'Asia/Ho_Chi_Minh')::date
        or v_birth < (now() at time zone 'Asia/Ho_Chi_Minh')::date - interval '130 years' then
        raise exception 'HMS: Ngày sinh trong tài khoản không hợp lệ. Vui lòng liên hệ lễ tân.';
    end if;
    v_phone := regexp_replace(coalesce(v_meta->>'phone',''), '[[:space:]().-]', '', 'g');
    if v_phone !~ '^(0[0-9]{9,10}|\+84[0-9]{9,10})$' then
        raise exception 'HMS: Số điện thoại trong tài khoản không hợp lệ. Vui lòng liên hệ lễ tân.';
    end if;
    begin
        insert into public.patients(user_id,patient_code,full_name,date_of_birth,gender,phone,email)
        values(p_user_id,'BN-'||upper(replace(p_user_id::text,'-','')),btrim(v_meta->>'full_name'),
            v_birth,v_meta->>'gender',v_phone,v_user.email)
        returning * into v_profile;
    exception when unique_violation then
        raise exception 'HMS: Điện thoại hoặc email đã thuộc một hồ sơ bệnh nhân. Vui lòng liên hệ lễ tân để liên kết hồ sơ.';
    end;
    return v_profile;
end;
$$;

-- Giữ nguyên trigger 001; thay nội dung hàm để tạo account và hồ sơ trong cùng transaction đăng ký.
create or replace function public.hms_create_user_account()
returns trigger language plpgsql security definer set search_path = '' as $$
begin
    insert into public.user_accounts(id,role,is_locked) values(new.id,'patient',false);
    -- Tài khoản tạo bằng công cụ quản trị có thể chưa có metadata; lễ tân sẽ liên kết sau.
    if coalesce(btrim(new.raw_user_meta_data->>'full_name'),'') <> ''
        and new.raw_user_meta_data ? 'date_of_birth' and new.raw_user_meta_data ? 'phone'
        and new.raw_user_meta_data ? 'gender' then
        perform public.hms_insert_patient_for_user(new.id);
    end if;
    return new;
end;
$$;

create or replace function public.hms_patient_ensure_profile()
returns setof public.patients language plpgsql security definer set search_path = '' as $$
declare v_id uuid := public.hms_patient_require_user();
begin
    return next public.hms_insert_patient_for_user(v_id);
end;
$$;

create or replace function public.hms_patient_update_profile(p_phone text,p_email text,p_address text)
returns setof public.patients language plpgsql security definer set search_path = '' as $$
declare v_id uuid := public.hms_patient_require_user(); v_old public.patients; v_new public.patients;
begin
    p_phone := regexp_replace(coalesce(p_phone,''), '[[:space:]().-]', '', 'g');
    p_email := nullif(btrim(p_email),''); p_address := nullif(btrim(p_address),'');
    if p_phone !~ '^(0[0-9]{9,10}|\+84[0-9]{9,10})$' then raise exception 'HMS: Số điện thoại không hợp lệ.'; end if;
    if p_email is not null and (length(p_email)>254 or p_email !~ '^[^[:space:]@]+@[^[:space:]@]+\.[^[:space:]@]+$') then
        raise exception 'HMS: Email liên hệ không hợp lệ.';
    end if;
    if length(p_address)>500 then raise exception 'HMS: Địa chỉ tối đa 500 ký tự.'; end if;
    select * into v_old from public.patients where user_id=v_id for update;
    if not found then raise exception 'HMS: Chưa có hồ sơ bệnh nhân.'; end if;
    update public.patients set phone=p_phone,email=p_email,address=p_address where id=v_old.id returning * into v_new;
    insert into public.audit_logs(patient_id,changed_by,action,details)
    values(v_old.id,v_id,'patient_profile_updated',jsonb_build_object(
        'before',jsonb_build_object('phone',v_old.phone,'email',v_old.email,'address',v_old.address),
        'after',jsonb_build_object('phone',v_new.phone,'email',v_new.email,'address',v_new.address)));
    return next v_new;
end;
$$;

create or replace function public.hms_patient_doctors()
returns table(id uuid,full_name text,specialty text)
language plpgsql stable security definer set search_path = '' as $$
begin
    perform public.hms_patient_require_user();
    return query select d.id,d.full_name,d.specialty from public.doctors d
    where d.user_id is null or exists(select 1 from public.user_accounts a where a.id=d.user_id and not a.is_locked)
    order by d.specialty,d.full_name;
end;
$$;

-- Lịch tuần dùng khi bệnh nhân mở thông tin bác sĩ trước khi chọn ngày khám.
create or replace function public.hms_patient_doctor_schedule(p_doctor_id uuid)
returns table(day_of_week integer,start_time time,end_time time)
language plpgsql stable security definer set search_path = '' as $$
begin
    perform public.hms_patient_require_user();
    if not exists(select 1 from public.hms_patient_doctors() d where d.id=p_doctor_id) then
        raise exception 'HMS: Không tìm thấy bác sĩ phù hợp.';
    end if;
    return query select s.day_of_week,s.start_time,s.end_time from public.doctor_schedules s
        where s.doctor_id=p_doctor_id order by s.day_of_week,s.start_time;
end;
$$;

create or replace function public.hms_patient_available_slots(p_doctor_id uuid,p_date date)
returns table(slot_time time)
language plpgsql stable security definer set search_path = '' as $$
declare v_user uuid := public.hms_patient_require_user(); v_patient uuid;
    v_now timestamp := now() at time zone 'Asia/Ho_Chi_Minh';
begin
    if p_date is null or p_date < v_now::date or p_date > v_now::date+90 then
        raise exception 'HMS: Chọn ngày khám trong 90 ngày tới.';
    end if;
    select p.id into v_patient from public.patients p where p.user_id=v_user;
    if v_patient is null then raise exception 'HMS: Chưa có hồ sơ bệnh nhân.'; end if;
    return query
    select distinct g.t::time from public.doctor_schedules s
    cross join lateral generate_series(p_date+s.start_time,
        p_date+s.end_time-make_interval(mins=>public.hms_slot_minutes()),
        make_interval(mins=>public.hms_slot_minutes())) g(t)
    where s.doctor_id=p_doctor_id and s.day_of_week=extract(isodow from p_date)::int
        and g.t>v_now
        and exists(select 1 from public.hms_patient_doctors() d where d.id=p_doctor_id)
        and not exists(select 1 from public.appointments a
            where (a.doctor_id=p_doctor_id or a.patient_id=v_patient) and a.appointment_date=p_date
            and a.status not in ('cancelled','canceled','rejected')
            and abs(extract(epoch from (a.appointment_time-g.t::time))) < public.hms_slot_minutes()*60)
    order by 1;
end;
$$;

-- Chặn trùng bác sĩ VÀ trùng bệnh nhân, kể cả khi ghi từ module lễ tân.
-- Advisory lock theo bệnh nhân/ngày rồi bác sĩ/ngày giúp các yêu cầu đồng thời được kiểm tra tuần tự.
create or replace function public.hms_check_appointment_overlap()
returns trigger language plpgsql security definer set search_path = '' as $$
begin
    if new.status in ('cancelled','canceled','rejected') then return new; end if;
    if tg_op='UPDATE' then
        if old.status not in ('cancelled','canceled','rejected')
            and new.doctor_id=old.doctor_id and new.patient_id=old.patient_id
            and new.appointment_date=old.appointment_date and new.appointment_time=old.appointment_time then
            return new;
        end if;
    end if;
    perform pg_advisory_xact_lock(hashtextextended('patient:'||new.patient_id::text||':'||new.appointment_date::text,0));
    perform pg_advisory_xact_lock(hashtextextended('doctor:'||new.doctor_id::text||':'||new.appointment_date::text,0));
    if exists(select 1 from public.appointments a where a.id<>new.id
        and (a.doctor_id=new.doctor_id or a.patient_id=new.patient_id)
        and a.appointment_date=new.appointment_date and a.status not in ('cancelled','canceled','rejected')
        and abs(extract(epoch from (a.appointment_time-new.appointment_time))) < public.hms_slot_minutes()*60) then
        raise exception 'HMS: Khung giờ bị trùng lịch bác sĩ hoặc lịch khám của bạn. Vui lòng chọn giờ khác.';
    end if;
    return new;
end;
$$;
drop trigger if exists hms_appointment_overlap on public.appointments;
create trigger hms_appointment_overlap before insert or update of doctor_id,patient_id,appointment_date,appointment_time,status
on public.appointments for each row execute function public.hms_check_appointment_overlap();

-- Các hàm trả về danh sách được lọc bằng hồ sơ gắn với auth.uid(), không nhận patient_id từ client.
create or replace function public.hms_patient_appointments()
returns table(id uuid,doctor_id uuid,doctor_name text,specialty text,appointment_date date,
    appointment_time time,reason text,status text,cancellation_reason text)
language plpgsql stable security definer set search_path = '' as $$
declare v_user uuid := public.hms_patient_require_user();
begin
    return query select a.id,a.doctor_id,d.full_name,d.specialty,a.appointment_date,a.appointment_time,
        a.reason,a.status,a.cancellation_reason
    from public.appointments a join public.patients p on p.id=a.patient_id join public.doctors d on d.id=a.doctor_id
    where p.user_id=v_user order by a.appointment_date desc,a.appointment_time desc;
end;
$$;

create or replace function public.hms_patient_book(p_doctor_id uuid,p_date date,p_time time,p_reason text)
returns table(id uuid,doctor_id uuid,doctor_name text,specialty text,appointment_date date,
    appointment_time time,reason text,status text,cancellation_reason text)
language plpgsql security definer set search_path = '' as $$
declare v_user uuid := public.hms_patient_require_user(); v_patient uuid; v_id uuid;
begin
    if p_doctor_id is null or p_time is null then raise exception 'HMS: Vui lòng chọn bác sĩ và giờ khám.'; end if;
    if length(coalesce(p_reason,''))>1000 then raise exception 'HMS: Lý do khám tối đa 1000 ký tự.'; end if;
    select p.id into v_patient from public.patients p where p.user_id=v_user;
    if v_patient is null then raise exception 'HMS: Chưa có hồ sơ bệnh nhân.'; end if;
    perform pg_advisory_xact_lock(hashtextextended('patient:'||v_patient::text||':'||p_date::text,0));
    perform pg_advisory_xact_lock(hashtextextended('doctor:'||p_doctor_id::text||':'||p_date::text,0));
    if not exists(select 1 from public.hms_patient_available_slots(p_doctor_id,p_date) s where s.slot_time=p_time) then
        raise exception 'HMS: Khung giờ không còn trống hoặc ngoài lịch làm việc. Vui lòng tải lại khung giờ.';
    end if;
    insert into public.appointments(patient_id,doctor_id,appointment_date,appointment_time,reason,status)
        values(v_patient,p_doctor_id,p_date,p_time,nullif(btrim(p_reason),''),'pending') returning appointments.id into v_id;
    insert into public.audit_logs(patient_id,changed_by,action,details)
        values(v_patient,v_user,'patient_appointment_booked',jsonb_build_object('appointment_id',v_id));
    return query select a.* from public.hms_patient_appointments() a where a.id=v_id;
end;
$$;

create or replace function public.hms_patient_cancel(p_id uuid,p_reason text)
returns table(id uuid,doctor_id uuid,doctor_name text,specialty text,appointment_date date,
    appointment_time time,reason text,status text,cancellation_reason text)
language plpgsql security definer set search_path = '' as $$
declare v_user uuid := public.hms_patient_require_user(); v_item public.appointments;
begin
    if coalesce(btrim(p_reason),'')='' or length(p_reason)>1000 then raise exception 'HMS: Nhập lý do hủy, tối đa 1000 ký tự.'; end if;
    select a.* into v_item from public.appointments a join public.patients p on p.id=a.patient_id
        where a.id=p_id and p.user_id=v_user for update of a;
    if not found then raise exception 'HMS: Không tìm thấy lịch khám của bạn.'; end if;
    if v_item.status not in ('pending','confirmed') or v_item.appointment_date+v_item.appointment_time <= (now() at time zone 'Asia/Ho_Chi_Minh') then
        raise exception 'HMS: Chỉ được hủy lịch chưa đến giờ khám, đang chờ hoặc đã xác nhận.';
    end if;
    update public.appointments set status='cancelled',cancellation_reason=btrim(p_reason) where appointments.id=p_id;
    insert into public.audit_logs(patient_id,changed_by,action,details)
        values(v_item.patient_id,v_user,'patient_appointment_cancelled',jsonb_build_object('appointment_id',p_id,'reason',btrim(p_reason)));
    return query select a.* from public.hms_patient_appointments() a where a.id=p_id;
end;
$$;

create or replace function public.hms_patient_records()
returns table(id uuid,appointment_id uuid,doctor_name text,specialty text,appointment_date date,
    diagnosis text,prescription text,treatment_notes text)
language plpgsql stable security definer set search_path = '' as $$
declare v_user uuid := public.hms_patient_require_user();
begin
    return query select r.id,r.appointment_id,d.full_name,d.specialty,a.appointment_date,
        r.diagnosis,r.prescription,r.treatment_notes
    from public.medical_records r join public.patients p on p.id=r.patient_id
    join public.appointments a on a.id=r.appointment_id and a.patient_id=r.patient_id
    join public.doctors d on d.id=r.doctor_id
    where p.user_id=v_user and r.status='final'
    order by a.appointment_date desc,r.created_at desc;
end;
$$;

-- Bệnh nhân truy cập bảng nghiệp vụ qua các RPC trên. Policy RESTRICTIVE vẫn chặn
-- truy vấn bảng trực tiếp ngay cả khi nhóm có policy permissive rộng. Các vai trò khác giữ policy hiện có.
do $$
declare t text;
begin
    foreach t in array array['patients','doctors','doctor_schedules','appointments','medical_records','audit_logs','receptionists'] loop
        execute format('alter table public.%I enable row level security',t);
        execute format('drop policy if exists hms_patient_rpc_only on public.%I',t);
        execute format('create policy hms_patient_rpc_only on public.%I as restrictive for all to authenticated using (not public.hms_is_patient_account()) with check (not public.hms_is_patient_account())',t);
        -- Ngăn truy cập chưa đăng nhập trong trường hợp có GRANT/policy rộng từ trước.
        execute format('drop policy if exists hms_no_anonymous_access on public.%I',t);
        execute format('create policy hms_no_anonymous_access on public.%I as restrictive for all to anon using (false) with check (false)',t);
    end loop;
end;
$$;

-- Nhật ký chỉ được ghi bên trong các RPC SECURITY DEFINER; client không được sửa/xóa trực tiếp.
drop policy if exists hms_audit_logs_rpc_only on public.audit_logs;
create policy hms_audit_logs_rpc_only on public.audit_logs as restrictive for all to authenticated
    using (false) with check (false);

-- Không để mặc định EXECUTE cho PUBLIC trên các hàm security definer.
revoke all on function public.hms_slot_minutes() from public,anon,authenticated;
revoke all on function public.hms_is_patient_account() from public,anon,authenticated;
grant execute on function public.hms_is_patient_account() to authenticated;
revoke all on function public.hms_patient_require_user() from public,anon,authenticated;
revoke all on function public.hms_insert_patient_for_user(uuid) from public,anon,authenticated;
revoke all on function public.hms_create_user_account() from public,anon,authenticated;
revoke all on function public.hms_check_appointment_overlap() from public,anon,authenticated;

do $$
declare f record;
begin
    for f in select p.oid::regprocedure as signature from pg_proc p join pg_namespace n on n.oid=p.pronamespace
        where n.nspname='public' and p.proname in ('hms_patient_ensure_profile','hms_patient_update_profile',
            'hms_patient_doctors','hms_patient_doctor_schedule','hms_patient_available_slots','hms_patient_appointments',
            'hms_patient_book','hms_patient_cancel','hms_patient_records') loop
        execute format('revoke all on function %s from public,anon,authenticated',f.signature);
        execute format('grant execute on function %s to authenticated',f.signature);
    end loop;
end;
$$;

create index if not exists hms_appointments_doctor_day on public.appointments(doctor_id,appointment_date,appointment_time);
create index if not exists hms_appointments_patient_day on public.appointments(patient_id,appointment_date,appointment_time);
create index if not exists hms_records_patient on public.medical_records(patient_id,status);
notify pgrst,'reload schema';
commit;
