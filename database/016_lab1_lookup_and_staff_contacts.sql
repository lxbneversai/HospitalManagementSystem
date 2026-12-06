-- Chạy sau 011 và 015. Không sửa hoặc hợp nhất hồ sơ đã lưu.
begin;

create or replace function public.hms_doctor_appointments(
    p_query text default '', p_from date default null, p_to date default null
)
returns table(
    id uuid, patient_id uuid, patient_code text, patient_name text, date_of_birth date,
    gender text, phone text, email text, address text, medical_history text,
    appointment_date date, appointment_time time, reason text, status text, cancellation_reason text
)
language plpgsql stable security definer set search_path = '' as $$
declare
    v_doctor uuid := public.hms_doctor_require_id();
    v_query text := lower(btrim(coalesce(p_query, '')));
begin
    return query
    select a.id, p.id, p.patient_code, p.full_name, p.date_of_birth, p.gender, p.phone,
           p.email, p.address, p.medical_history, a.appointment_date, a.appointment_time,
           a.reason, a.status, a.cancellation_reason
    from public.appointments a
    join public.patients p on p.id = a.patient_id
    where a.doctor_id = v_doctor
      and (v_query = '' or lower(concat_ws(' ', p.full_name, p.patient_code, a.id::text,
                'LH-' || left(a.id::text, 8))) like '%' || v_query || '%')
      and (p_from is null or a.appointment_date >= p_from)
      and (p_to is null or a.appointment_date <= p_to)
    order by a.appointment_date desc, a.appointment_time desc;
end;
$$;

-- Đồng nhất đầu 0/+84 và các ký tự trình bày số điện thoại. Email không phân biệt hoa thường.
-- Chỉ tạo chỉ mục khi có thể áp dụng tính duy nhất mà vẫn giữ nguyên dữ liệu cũ.
lock table public.receptionists in share row exclusive mode;
do $$
begin
    if exists (
        select 1
        from public.receptionists r
        where public.hms_receptionist_phone_key(r.phone) <> ''
        group by public.hms_receptionist_phone_key(r.phone)
        having count(*) > 1
    ) then
        raise exception 'HMS: Có hồ sơ lễ tân trùng số điện thoại. Đối chiếu các hồ sơ trước khi chạy lại migration 016.';
    end if;
    if exists (
        select 1
        from public.receptionists r
        where nullif(btrim(r.email), '') is not null
        group by lower(btrim(r.email))
        having count(*) > 1
    ) then
        raise exception 'HMS: Có hồ sơ lễ tân trùng email. Đối chiếu các hồ sơ trước khi chạy lại migration 016.';
    end if;
end;
$$;

create unique index if not exists hms_receptionists_phone_key_uq
on public.receptionists (public.hms_receptionist_phone_key(phone))
where public.hms_receptionist_phone_key(phone) <> '';

create unique index if not exists hms_receptionists_email_key_uq
on public.receptionists (lower(btrim(email)))
where nullif(btrim(email), '') is not null;

create or replace function public.hms_admin_save_receptionist(
    p_id uuid, p_code text, p_full_name text, p_phone text,
    p_email text default null, p_work_shift text default null
)
returns setof public.receptionists
language plpgsql security definer set search_path = '' as $$
declare
    v_actor uuid := public.hms_admin_require_user();
    v_row public.receptionists;
    v_name text := btrim(coalesce(p_full_name, ''));
    v_phone text := regexp_replace(coalesce(p_phone, ''), '[[:space:]().-]', '', 'g');
    v_email text := nullif(btrim(p_email), '');
    v_shift text := nullif(btrim(p_work_shift), '');
begin
    if length(v_name) not between 2 and 150 then
        raise exception 'HMS: Vui lòng nhập họ tên nhân viên từ 2 đến 150 ký tự.';
    end if;
    if v_phone !~ '^(0[0-9]{9,10}|\+84[0-9]{9,10})$' then
        raise exception 'HMS: Số điện thoại không hợp lệ.';
    end if;
    if v_email is not null and (length(v_email) > 254 or v_email !~ '^[^[:space:]@]+@[^[:space:]@]+\.[^[:space:]@]+$') then
        raise exception 'HMS: Email không hợp lệ.';
    end if;
    if length(v_shift) > 100 then
        raise exception 'HMS: Ca làm việc tối đa 100 ký tự.';
    end if;

    if p_id is null then
        insert into public.receptionists(employee_code, full_name, phone, email, work_shift)
        values (null, v_name, v_phone, v_email, v_shift) returning * into v_row;
    else
        update public.receptionists r
        set full_name = v_name, phone = v_phone, email = v_email, work_shift = v_shift
        where r.id = p_id returning * into v_row;
        if not found then raise exception 'HMS: Không tìm thấy hồ sơ lễ tân.'; end if;
    end if;
    insert into public.audit_logs(changed_by, action, details)
    values (v_actor, case when p_id is null then 'admin_receptionist_created' else 'admin_receptionist_updated' end,
            jsonb_build_object('receptionist_id', v_row.id, 'employee_code', v_row.employee_code));
    return next v_row;
end;
$$;

notify pgrst, 'reload schema';
commit;
