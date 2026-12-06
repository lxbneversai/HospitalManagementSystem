-- Chạy sau các migration nền của dự án để đồng bộ lịch khám, bệnh án và hồ sơ bệnh nhân.
begin;

create or replace function public.hms_schedule_covers_slot(p_start time, p_end time, p_time time)
returns boolean language sql immutable set search_path = '' as $$
    select p_time >= p_start
       and p_end - p_time >= make_interval(mins => public.hms_slot_minutes())
       and mod(extract(epoch from (p_time - p_start)), public.hms_slot_minutes() * 60) = 0;
$$;
revoke all on function public.hms_schedule_covers_slot(time, time, time) from public, anon, authenticated;

create or replace function public.hms_patient_doctors()
returns table(id uuid,full_name text,specialty text)
language plpgsql stable security definer set search_path = '' as $$
begin
    perform public.hms_patient_require_user();
    return query select d.id,d.full_name,d.specialty from public.doctors d
    where d.user_id is null or exists (
        select 1 from public.user_accounts a where a.id=d.user_id and a.role='doctor' and not a.is_locked
    )
    order by d.specialty,d.full_name;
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
    -- Khóa đọc cùng hàng bác sĩ mà quản trị viên khóa khi sửa ca làm.
    perform 1 from public.doctors d where d.id = p_doctor_id for key share;
    if not found then raise exception 'HMS: Không tìm thấy bác sĩ phù hợp.'; end if;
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

create or replace function public.hms_admin_save_doctor_schedules(p_doctor_id uuid, p_schedules jsonb)
returns integer
language plpgsql security definer set search_path = '' as $$
declare
    v_actor uuid := public.hms_admin_require_user();
    v_before jsonb;
    v_count integer;
begin
    if p_doctor_id is null then raise exception 'HMS: Không xác định được bác sĩ.'; end if;
    perform 1 from public.doctors d where d.id = p_doctor_id for update;
    if not found then raise exception 'HMS: Không tìm thấy hồ sơ bác sĩ.'; end if;
    if p_schedules is null or jsonb_typeof(p_schedules) <> 'array' or jsonb_array_length(p_schedules) > 21 then
        raise exception 'HMS: Danh sách lịch làm việc không hợp lệ.';
    end if;

    if exists (
        select 1
        from jsonb_array_elements(p_schedules) with ordinality a(value, ord)
        where coalesce(a.value->>'day_of_week','') !~ '^[1-7]$'
           or coalesce(a.value->>'start_time','') !~ '^([01][0-9]|2[0-3]):[0-5][0-9](:[0-5][0-9])?$'
           or coalesce(a.value->>'end_time','') !~ '^([01][0-9]|2[0-3]):[0-5][0-9](:[0-5][0-9])?$'
    ) then
        raise exception 'HMS: Ngày hoặc giờ làm việc không hợp lệ.';
    end if;
    if exists (
        with slots as (
            select ord,
                   (value->>'day_of_week')::integer as day_of_week,
                   (value->>'start_time')::time as start_time,
                   (value->>'end_time')::time as end_time
            from jsonb_array_elements(p_schedules) with ordinality a(value, ord)
        )
        select 1 from slots s where s.end_time <= s.start_time
    ) then
        raise exception 'HMS: Giờ kết thúc phải sau giờ bắt đầu.';
    end if;
    if exists (
        with slots as (
            select ord,
                   (value->>'day_of_week')::integer as day_of_week,
                   (value->>'start_time')::time as start_time,
                   (value->>'end_time')::time as end_time
            from jsonb_array_elements(p_schedules) with ordinality a(value, ord)
        )
        select 1 from slots a join slots b
          on a.day_of_week = b.day_of_week and a.ord < b.ord
         and a.start_time < b.end_time and b.start_time < a.end_time
    ) then
        raise exception 'HMS: Các khung giờ trong cùng ngày không được chồng lấn.';
    end if;

    if exists (
        with slots as (
            select (value->>'day_of_week')::integer as day_of_week,
                   (value->>'start_time')::time as start_time,
                   (value->>'end_time')::time as end_time
            from jsonb_array_elements(p_schedules) as proposed(value)
        )
        select 1 from public.appointments a
        where a.doctor_id = p_doctor_id and a.status in ('pending', 'confirmed')
          and a.appointment_date + a.appointment_time + make_interval(mins => public.hms_slot_minutes())
              > (now() at time zone 'Asia/Ho_Chi_Minh')
          and exists (
              select 1 from public.doctor_schedules current_slot
              where current_slot.doctor_id = p_doctor_id
                and current_slot.day_of_week = extract(isodow from a.appointment_date)
                and public.hms_schedule_covers_slot(current_slot.start_time, current_slot.end_time, a.appointment_time)
          )
          and not exists (
              select 1 from slots s where s.day_of_week = extract(isodow from a.appointment_date)
                and public.hms_schedule_covers_slot(s.start_time, s.end_time, a.appointment_time)
          )
    ) then
        raise exception 'HMS: Ca làm mới bỏ khung giờ của lịch khám đang chờ hoặc đã xác nhận. Hãy xử lý lịch khám trước khi sửa ca.';
    end if;

    select coalesce(jsonb_agg(jsonb_build_object(
        'day_of_week', s.day_of_week,
        'start_time', s.start_time,
        'end_time', s.end_time
    ) order by s.day_of_week, s.start_time), '[]'::jsonb)
    into v_before from public.doctor_schedules s where s.doctor_id = p_doctor_id;

    delete from public.doctor_schedules where doctor_id = p_doctor_id;
    insert into public.doctor_schedules(doctor_id, day_of_week, start_time, end_time)
    select p_doctor_id,
           (value->>'day_of_week')::integer,
           (value->>'start_time')::time,
           (value->>'end_time')::time
    from jsonb_array_elements(p_schedules) as slots(value);

    v_count := jsonb_array_length(p_schedules);
    insert into public.audit_logs(changed_by, action, details)
    values(v_actor, 'admin_doctor_schedule_updated', jsonb_build_object(
        'doctor_id', p_doctor_id,
        'old_schedule', v_before,
        'new_schedule', p_schedules
    ));
    return v_count;
end;
$$;

create or replace function public.hms_check_confirmed_appointment_schedule()
returns trigger language plpgsql security definer set search_path = '' as $$
begin
    -- Chờ thao tác cập nhật ca làm đang chạy trước khi xác nhận lịch.
    perform 1 from public.doctors d where d.id = new.doctor_id for key share;
    if not exists (
        select 1 from public.doctor_schedules s
        where s.doctor_id = new.doctor_id and s.day_of_week = extract(isodow from new.appointment_date)
          and public.hms_schedule_covers_slot(s.start_time, s.end_time, new.appointment_time)
    ) then
        raise exception 'HMS: Lịch hẹn nằm ngoài khung giờ làm việc của bác sĩ. Hãy kiểm tra lại ca làm.';
    end if;
    return new;
end;
$$;
revoke all on function public.hms_check_confirmed_appointment_schedule() from public, anon, authenticated;

drop trigger if exists hms_appointment_confirmed_schedule on public.appointments;
create trigger hms_appointment_confirmed_schedule before update of status on public.appointments
    for each row when (new.status = 'confirmed' and old.status is distinct from new.status)
    execute function public.hms_check_confirmed_appointment_schedule();

create or replace function public.hms_doctor_save_record(p_appointment_id uuid,p_diagnosis text,p_prescription text,p_notes text,p_final boolean default false)
returns setof public.medical_records language plpgsql security definer set search_path = '' as $$
declare v_doctor uuid := public.hms_doctor_require_id(); v_user uuid := auth.uid(); v_appointment public.appointments; v_record public.medical_records;
begin
 if coalesce(btrim(p_diagnosis),'')='' then raise exception 'HMS: Chẩn đoán là bắt buộc.'; end if;
 if length(p_diagnosis)>5000 or length(coalesce(p_prescription,''))>10000 or length(coalesce(p_notes,''))>10000 then raise exception 'HMS: Nội dung hồ sơ vượt quá giới hạn cho phép.'; end if;
 select a.* into v_appointment from public.appointments a where a.id=p_appointment_id and a.doctor_id=v_doctor
   and a.status in ('confirmed','completed') and a.appointment_date+a.appointment_time <= (now() at time zone 'Asia/Ho_Chi_Minh') for update;
 if not found then raise exception 'HMS: Chỉ lập hồ sơ cho lịch khám đã đến giờ và được xác nhận.'; end if;
 insert into public.medical_records(patient_id,appointment_id,doctor_id,diagnosis,prescription,treatment_notes,status)
 values(v_appointment.patient_id,v_appointment.id,v_doctor,btrim(p_diagnosis),nullif(btrim(p_prescription),''),nullif(btrim(p_notes),''),case when p_final then 'final' else 'draft' end)
 on conflict(appointment_id) do update set diagnosis=excluded.diagnosis,prescription=excluded.prescription,treatment_notes=excluded.treatment_notes,
   status=case when p_final then 'final' else public.medical_records.status end,updated_at=now()
 where public.medical_records.doctor_id=v_doctor
   and (p_final is true or public.medical_records.status is distinct from 'final')
 returning * into v_record;
 if not found then
  if exists(select 1 from public.medical_records r
      where r.appointment_id=p_appointment_id and r.doctor_id=v_doctor and r.status='final') then
   raise exception 'HMS: Hồ sơ đã hoàn tất. Hãy tải lại hồ sơ để cập nhật.';
  end if;
  raise exception 'HMS: Hồ sơ này không thuộc bác sĩ đang đăng nhập.';
 end if;
 if p_final then update public.appointments set status='completed' where id=v_appointment.id and doctor_id=v_doctor; end if;
 insert into public.audit_logs(medical_record_id,patient_id,changed_by,action,details)
 values(v_record.id,v_record.patient_id,v_user,case when p_final then 'doctor_record_finalized' else 'doctor_record_saved' end,jsonb_build_object('appointment_id',v_appointment.id));
 return next v_record;
end;
$$;

create or replace function public.hms_receptionist_patient_input(
    p_full_name text,p_date_of_birth date,p_gender text,p_phone text,p_email text,p_address text,p_medical_history text)
returns public.patients language plpgsql stable set search_path = '' as $$
declare v_input public.patients;
begin
    v_input.full_name := btrim(coalesce(p_full_name,''), E' \t\r\n');
    v_input.date_of_birth := p_date_of_birth;
    v_input.gender := btrim(coalesce(p_gender,''));
    v_input.phone := regexp_replace(coalesce(p_phone,''),'[[:space:]().-]','','g');
    v_input.email := nullif(btrim(p_email),'');
    v_input.address := nullif(btrim(p_address),'');
    v_input.medical_history := nullif(btrim(p_medical_history),'');
    if v_input.full_name='' or length(v_input.full_name)>150 then
        raise exception 'HMS: Vui lòng nhập họ và tên bệnh nhân hợp lệ (tối đa 150 ký tự).';
    end if;
    if v_input.date_of_birth is null or v_input.date_of_birth < (now() at time zone 'Asia/Ho_Chi_Minh')::date - interval '130 years'
        or v_input.date_of_birth>(now() at time zone 'Asia/Ho_Chi_Minh')::date then
        raise exception 'HMS: Ngày sinh không hợp lệ.';
    end if;
    if v_input.gender not in ('Nam','Nữ') then raise exception 'HMS: Vui lòng chọn giới tính.'; end if;
    if v_input.phone !~ '^(0[0-9]{9,10}|\+84[0-9]{9,10})$' then
        raise exception 'HMS: Số điện thoại không hợp lệ.';
    end if;
    if v_input.email is not null and (length(v_input.email)>254 or v_input.email !~ '^[^[:space:]@]+@[^[:space:]@]+\.[^[:space:]@]+$') then
        raise exception 'HMS: Địa chỉ email không hợp lệ.';
    end if;
    if length(v_input.address)>500 then raise exception 'HMS: Địa chỉ tối đa 500 ký tự.'; end if;
    if length(v_input.medical_history)>1000 then raise exception 'HMS: Tiền sử bệnh tối đa 1000 ký tự.'; end if;
    return v_input;
end;
$$;

create or replace function public.hms_receptionist_update_patient(
    p_id uuid, p_full_name text, p_date_of_birth date, p_gender text, p_phone text,
    p_email text, p_address text, p_medical_history text, p_expected_profile jsonb)
returns setof public.patients language plpgsql security definer set search_path = '' as $$
declare v_current jsonb;
begin
    perform public.hms_receptionist_require_id();
    select jsonb_build_object(
        'full_name', p.full_name, 'date_of_birth', p.date_of_birth, 'gender', p.gender,
        'phone', p.phone, 'email', p.email, 'address', p.address, 'medical_history', p.medical_history
    ) into v_current
    from public.patients p where p.id = p_id for update;
    if not found then raise exception 'HMS: Không tìm thấy hồ sơ bệnh nhân.'; end if;
    if jsonb_strip_nulls(v_current) is distinct from jsonb_strip_nulls(p_expected_profile) then
        raise exception 'HMS: Hồ sơ đã thay đổi. Hãy đóng form và bấm Tải lại trước khi sửa tiếp.';
    end if;

    -- Dùng lại đường cập nhật và ghi nhật ký của module Lễ tân khi hồ sơ còn đúng phiên bản.
    return query select * from public.hms_receptionist_update_patient(
        p_id, p_full_name, p_date_of_birth, p_gender, p_phone, p_email, p_address, p_medical_history);
end;
$$;
-- Các ứng dụng phải gửi dữ liệu đối chiếu khi lưu. Hàm tám tham số dùng nội bộ.
revoke all on function public.hms_receptionist_update_patient(uuid, text, date, text, text, text, text, text)
    from public, anon, authenticated;
revoke all on function public.hms_receptionist_update_patient(uuid, text, date, text, text, text, text, text, jsonb)
    from public, anon, authenticated;
grant execute on function public.hms_receptionist_update_patient(uuid, text, date, text, text, text, text, text, jsonb)
    to authenticated;

notify pgrst, 'reload schema';
commit;
