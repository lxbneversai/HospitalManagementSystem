-- Chạy sau 003_patient_module.sql trong Supabase SQL Editor.
-- Các bác sĩ chỉ thao tác trên bệnh nhân có lịch khám gắn với hồ sơ bác sĩ đang đăng nhập.
begin;

create or replace function public.hms_doctor_require_id()
returns uuid language plpgsql stable security definer set search_path = '' as $$
declare v_user uuid := auth.uid(); v_doctor uuid;
begin
    if v_user is null then raise exception 'HMS: Vui lòng đăng nhập lại.'; end if;
    if not exists(select 1 from public.user_accounts where id=v_user and role='doctor' and not is_locked) then
        raise exception 'HMS: Tài khoản không có quyền Bác sĩ hoặc đang bị khóa.';
    end if;
    select d.id into v_doctor from public.doctors d where d.user_id=v_user;
    if v_doctor is null then raise exception 'HMS: Tài khoản chưa được liên kết hồ sơ bác sĩ.'; end if;
    return v_doctor;
end;
$$;

create or replace function public.hms_doctor_profile()
returns table(id uuid,doctor_code text,full_name text,specialty text,phone text,email text)
language plpgsql stable security definer set search_path = '' as $$
declare v_doctor uuid := public.hms_doctor_require_id();
begin return query select d.id,d.doctor_code,d.full_name,d.specialty,d.phone,d.email from public.doctors d where d.id=v_doctor; end;
$$;

create or replace function public.hms_doctor_schedule()
returns table(day_of_week integer,start_time time,end_time time)
language plpgsql stable security definer set search_path = '' as $$
declare v_doctor uuid := public.hms_doctor_require_id();
begin
 return query select s.day_of_week,s.start_time,s.end_time from public.doctor_schedules s
 where s.doctor_id=v_doctor order by s.day_of_week,s.start_time;
end;
$$;

create or replace function public.hms_doctor_appointments(p_query text default '',p_from date default null,p_to date default null)
returns table(id uuid,patient_id uuid,patient_code text,patient_name text,date_of_birth date,gender text,phone text,email text,address text,medical_history text,
    appointment_date date,appointment_time time,reason text,status text,cancellation_reason text)
language plpgsql stable security definer set search_path = '' as $$
declare v_doctor uuid := public.hms_doctor_require_id(); v_query text := lower(btrim(coalesce(p_query,'')));
begin
 return query select a.id,p.id,p.patient_code,p.full_name,p.date_of_birth,p.gender,p.phone,p.email,p.address,p.medical_history,
   a.appointment_date,a.appointment_time,a.reason,a.status,a.cancellation_reason
 from public.appointments a join public.patients p on p.id=a.patient_id
 where a.doctor_id=v_doctor and (v_query='' or lower(concat_ws(' ',p.full_name,p.patient_code,a.id::text)) like '%'||v_query||'%')
   and (p_from is null or a.appointment_date>=p_from) and (p_to is null or a.appointment_date<=p_to)
 order by a.appointment_date desc,a.appointment_time desc;
end;
$$;

create or replace function public.hms_doctor_patients(p_query text default '')
returns table(id uuid,patient_code text,full_name text,date_of_birth date,gender text,phone text,email text,address text,medical_history text)
language plpgsql stable security definer set search_path = '' as $$
declare v_doctor uuid := public.hms_doctor_require_id(); v_query text := lower(btrim(coalesce(p_query,'')));
begin
 return query select distinct p.id,p.patient_code,p.full_name,p.date_of_birth,p.gender,p.phone,p.email,p.address,p.medical_history
 from public.patients p join public.appointments a on a.patient_id=p.id
 where a.doctor_id=v_doctor and (v_query='' or lower(concat_ws(' ',p.full_name,p.patient_code,p.phone)) like '%'||v_query||'%')
 order by p.full_name;
end;
$$;

create or replace function public.hms_doctor_update_patient(p_id uuid,p_phone text,p_email text,p_address text)
returns setof public.patients language plpgsql security definer set search_path = '' as $$
declare v_doctor uuid := public.hms_doctor_require_id(); v_user uuid := auth.uid(); v_patient public.patients;
begin
 p_phone := regexp_replace(coalesce(p_phone,''),'[[:space:]().-]','','g'); p_email := nullif(btrim(p_email),''); p_address := nullif(btrim(p_address),'');
 if p_phone !~ '^(0[0-9]{9,10}|\+84[0-9]{9,10})$' then raise exception 'HMS: Số điện thoại không hợp lệ.'; end if;
 if p_email is not null and (length(p_email)>254 or p_email !~ '^[^[:space:]@]+@[^[:space:]@]+\.[^[:space:]@]+$') then raise exception 'HMS: Email không hợp lệ.'; end if;
 if length(coalesce(p_address,''))>500 then raise exception 'HMS: Địa chỉ tối đa 500 ký tự.'; end if;
 update public.patients p set phone=p_phone,email=p_email,address=p_address
 where p.id=p_id and exists(select 1 from public.appointments a where a.patient_id=p.id and a.doctor_id=v_doctor)
 returning p.* into v_patient;
 if not found then raise exception 'HMS: Không tìm thấy bệnh nhân trong phạm vi được phân công.'; end if;
 insert into public.audit_logs(patient_id,changed_by,action,details) values(p_id,v_user,'doctor_patient_contact_updated',jsonb_build_object('phone',p_phone,'email',p_email,'address',p_address));
 return next v_patient;
end;
$$;

create or replace function public.hms_doctor_records(p_query text default '')
returns table(id uuid,appointment_id uuid,patient_id uuid,patient_code text,patient_name text,appointment_date date,appointment_time time,diagnosis text,prescription text,treatment_notes text,status text,updated_at timestamptz)
language plpgsql stable security definer set search_path = '' as $$
declare v_doctor uuid := public.hms_doctor_require_id(); v_query text := lower(btrim(coalesce(p_query,'')));
begin
 return query select r.id,r.appointment_id,r.patient_id,p.patient_code,p.full_name,a.appointment_date,a.appointment_time,r.diagnosis,r.prescription,r.treatment_notes,r.status,r.updated_at
 from public.medical_records r join public.patients p on p.id=r.patient_id join public.appointments a on a.id=r.appointment_id
 where r.doctor_id=v_doctor and (v_query='' or lower(concat_ws(' ',p.full_name,p.patient_code,r.id::text)) like '%'||v_query||'%')
 order by a.appointment_date desc,r.updated_at desc;
end;
$$;

create or replace function public.hms_doctor_record_candidates(p_query text default '')
returns table(appointment_id uuid,patient_id uuid,patient_code text,patient_name text,appointment_date date,appointment_time time,reason text)
language plpgsql stable security definer set search_path = '' as $$
declare v_doctor uuid := public.hms_doctor_require_id(); v_query text := lower(btrim(coalesce(p_query,'')));
begin
 return query select a.id,p.id,p.patient_code,p.full_name,a.appointment_date,a.appointment_time,a.reason
 from public.appointments a join public.patients p on p.id=a.patient_id
 where a.doctor_id=v_doctor and a.status in ('confirmed','completed')
   and a.appointment_date+a.appointment_time <= (now() at time zone 'Asia/Ho_Chi_Minh')
   and not exists(select 1 from public.medical_records r where r.appointment_id=a.id)
   and (v_query='' or lower(concat_ws(' ',p.full_name,p.patient_code)) like '%'||v_query||'%')
 order by a.appointment_date desc,a.appointment_time desc;
end;
$$;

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
 where public.medical_records.doctor_id=v_doctor returning * into v_record;
 if not found then raise exception 'HMS: Hồ sơ này không thuộc bác sĩ đang đăng nhập.'; end if;
 if p_final then update public.appointments set status='completed' where id=v_appointment.id and doctor_id=v_doctor; end if;
 insert into public.audit_logs(medical_record_id,patient_id,changed_by,action,details)
 values(v_record.id,v_record.patient_id,v_user,case when p_final then 'doctor_record_finalized' else 'doctor_record_saved' end,jsonb_build_object('appointment_id',v_appointment.id));
 return next v_record;
end;
$$;

-- Mọi truy cập bác sĩ đi qua các hàm trên; quyền được xác nhận lại bằng auth.uid() và user_accounts.
revoke all on function public.hms_doctor_require_id() from public,anon,authenticated;
do $$ declare f record; begin
 for f in select p.oid::regprocedure as signature from pg_proc p join pg_namespace n on n.oid=p.pronamespace
 where n.nspname='public' and p.proname in ('hms_doctor_profile','hms_doctor_schedule','hms_doctor_appointments','hms_doctor_patients','hms_doctor_update_patient','hms_doctor_records','hms_doctor_record_candidates','hms_doctor_save_record') loop
   execute format('revoke all on function %s from public,anon,authenticated',f.signature);
   execute format('grant execute on function %s to authenticated',f.signature);
 end loop;
end $$;
create index if not exists hms_records_doctor_day on public.medical_records(doctor_id,appointment_id);
notify pgrst,'reload schema';
commit;
