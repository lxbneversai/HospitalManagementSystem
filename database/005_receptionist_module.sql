-- Chạy sau 004_doctor_module.sql trong Supabase SQL Editor.
begin;

create or replace function public.hms_is_receptionist_account()
returns boolean language sql stable security definer set search_path = '' as $$
    select exists(select 1 from public.user_accounts where id=auth.uid() and role='receptionist');
$$;

create or replace function public.hms_receptionist_require_id()
returns uuid language plpgsql stable security definer set search_path = '' as $$
declare v_user uuid := auth.uid(); v_id uuid;
begin
    if v_user is null then raise exception 'HMS: Vui lòng đăng nhập lại.'; end if;
    if not exists(select 1 from public.user_accounts where id=v_user and role='receptionist' and not is_locked) then
        raise exception 'HMS: Tài khoản không có quyền Lễ tân hoặc đang bị khóa.';
    end if;
    select r.id into v_id from public.receptionists r where r.user_id=v_user;
    if v_id is null then
        raise exception 'HMS: Tài khoản chưa được liên kết hồ sơ lễ tân. Vui lòng liên hệ quản trị viên.';
    end if;
    return v_id;
end;
$$;

create or replace function public.hms_receptionist_ensure_profile()
returns setof public.receptionists language plpgsql stable security definer set search_path = '' as $$
declare v_id uuid := public.hms_receptionist_require_id();
begin
    return query select r.* from public.receptionists r where r.id=v_id;
end;
$$;

create or replace function public.hms_receptionist_patients(p_offset integer default 0)
returns setof public.patients language plpgsql stable security definer set search_path = '' as $$
begin
    perform public.hms_receptionist_require_id();
    return query select p.* from public.patients p order by p.full_name,p.id
        limit 51 offset greatest(p_offset,0);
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
    if v_input.date_of_birth is null or v_input.date_of_birth<date '1900-01-01'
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

create or replace function public.hms_receptionist_phone_key(p_phone text)
returns text language sql immutable set search_path = '' as $$
    select regexp_replace(regexp_replace(coalesce(p_phone,''),'[[:space:]().-]','','g'),'^\+84','0');
$$;

create or replace function public.hms_receptionist_check_patient_phone(p_id uuid,p_phone text)
returns void language plpgsql set search_path = '' as $$
declare v_phone text := public.hms_receptionist_phone_key(p_phone);
begin
    perform pg_advisory_xact_lock(hashtextextended('receptionist_phone:'||v_phone,0));
    if exists(select 1 from public.patients p where p.id is distinct from p_id
        and public.hms_receptionist_phone_key(p.phone)=v_phone) then
        raise exception 'HMS: Số điện thoại đã thuộc một hồ sơ bệnh nhân. Vui lòng tra cứu để cập nhật hồ sơ hiện có.';
    end if;
end;
$$;

create or replace function public.hms_receptionist_create_patient(
    p_full_name text,p_date_of_birth date,p_gender text,p_phone text,p_email text,p_address text,p_medical_history text)
returns setof public.patients language plpgsql security definer set search_path = '' as $$
declare v_input public.patients; v_new public.patients; v_id uuid := gen_random_uuid();
begin
    perform public.hms_receptionist_require_id();
    v_input := public.hms_receptionist_patient_input(p_full_name,p_date_of_birth,p_gender,p_phone,p_email,p_address,p_medical_history);
    perform public.hms_receptionist_check_patient_phone(null,v_input.phone);
    insert into public.patients(id,patient_code,full_name,date_of_birth,gender,phone,email,address,medical_history)
    values(v_id,'BN-'||upper(replace(v_id::text,'-','')),v_input.full_name,v_input.date_of_birth,
        v_input.gender,v_input.phone,v_input.email,v_input.address,v_input.medical_history)
    returning * into v_new;
    insert into public.audit_logs(patient_id,changed_by,action)
    values(v_new.id,auth.uid(),'receptionist_patient_created');
    return next v_new;
end;
$$;

create or replace function public.hms_receptionist_update_patient(
    p_id uuid,p_full_name text,p_date_of_birth date,p_gender text,p_phone text,p_email text,p_address text,p_medical_history text)
returns setof public.patients language plpgsql security definer set search_path = '' as $$
declare v_input public.patients; v_old public.patients; v_new public.patients;
begin
    perform public.hms_receptionist_require_id();
    v_input := public.hms_receptionist_patient_input(p_full_name,p_date_of_birth,p_gender,p_phone,p_email,p_address,p_medical_history);
    select p.* into v_old from public.patients p where p.id=p_id for update;
    if not found then raise exception 'HMS: Không tìm thấy hồ sơ bệnh nhân.'; end if;
    if public.hms_receptionist_phone_key(v_input.phone)<>public.hms_receptionist_phone_key(v_old.phone) then
        perform public.hms_receptionist_check_patient_phone(p_id,v_input.phone);
    end if;
    update public.patients set full_name=v_input.full_name,date_of_birth=v_input.date_of_birth,gender=v_input.gender,
        phone=v_input.phone,email=v_input.email,address=v_input.address,medical_history=v_input.medical_history
    where id=p_id returning * into v_new;
    insert into public.audit_logs(patient_id,changed_by,action,details)
    values(p_id,auth.uid(),'receptionist_patient_updated',case when v_old.medical_history is distinct from v_new.medical_history then
        jsonb_build_object('medical_history',jsonb_build_object('before',v_old.medical_history,'after',v_new.medical_history))
        else '{}'::jsonb end);
    return next v_new;
end;
$$;

create or replace function public.hms_receptionist_search_text(p_value text)
returns text language sql immutable set search_path = '' as $$
    select translate(lower(coalesce(p_value,'')), 'àáạảãâầấậẩẫăằắặẳẵèéẹẻẽêềếệểễìíịỉĩòóọỏõôồốộổỗơờớợởỡùúụủũưừứựửữỳýỵỷỹđ', 'aaaaaaaaaaaaaaaaaeeeeeeeeeeeiiiiiooooooooooooooooouuuuuuuuuuuyyyyyd');
$$;

create or replace function public.hms_receptionist_appointments(
    p_query text default '',p_doctor text default '',p_status text default '',
    p_from date default null,p_to date default null,p_offset integer default 0)
returns table(id uuid,patient_id uuid,patient_code text,patient_name text,patient_phone text,
    doctor_id uuid,doctor_name text,specialty text,appointment_date date,appointment_time time,
    reason text,status text,cancellation_reason text,confirmed_by uuid,can_cancel boolean)
language plpgsql stable security definer set search_path = '' as $$
declare v_query text := public.hms_receptionist_search_text(btrim(p_query));
    v_doctor text := public.hms_receptionist_search_text(btrim(p_doctor));
    v_status text := coalesce(p_status,'');
begin
    perform public.hms_receptionist_require_id();
    if p_from>p_to then raise exception 'HMS: Ngày kết thúc phải từ ngày bắt đầu trở đi.'; end if;
    return query
        select a.id,a.patient_id,coalesce(nullif(btrim(p.patient_code),''),'BN-'||upper(left(p.id::text,8))),
            p.full_name,p.phone,a.doctor_id,d.full_name,d.specialty,a.appointment_date,a.appointment_time,
            a.reason,a.status,a.cancellation_reason,a.confirmed_by,eligibility.can_cancel
        from public.appointments a
        join public.patients p on p.id=a.patient_id
        join public.doctors d on d.id=a.doctor_id
        cross join lateral (select a.status in ('pending','confirmed') and
            not exists(select 1 from public.medical_records r where r.appointment_id=a.id) as can_cancel) eligibility
        where (p_from is null or a.appointment_date>=p_from)
            and (p_to is null or a.appointment_date<=p_to)
            and (v_status='' or a.status=v_status or (v_status='cancelled' and a.status='canceled')
                or (v_status='cancellable' and eligibility.can_cancel))
            and (v_query='' or exists(
                select 1 from unnest(array[a.id::text,'LH-'||left(a.id::text,8),
                    p.full_name,coalesce(nullif(btrim(p.patient_code),''),'BN-'||left(p.id::text,8)),p.phone]) field(value)
                where strpos(public.hms_receptionist_search_text(field.value),v_query)>0)
                or (v_query ~ '^[+0-9 ().-]+$' and v_query ~ '[0-9]' and
                    strpos(public.hms_receptionist_phone_key(p.phone),public.hms_receptionist_phone_key(v_query))>0))
            and (v_doctor='' or exists(select 1 from unnest(array[d.full_name,d.doctor_code,d.specialty]) field(value)
                where strpos(public.hms_receptionist_search_text(field.value),v_doctor)>0))
        order by case when v_status='pending' then a.created_at end desc nulls last,
            a.appointment_date desc,a.appointment_time desc,a.id
        limit 51 offset greatest(p_offset,0);
end;
$$;

-- Khóa theo cùng thứ tự ở mọi lần xử lý hàng loạt. Một lịch không hợp lệ sẽ rollback toàn bộ.
create or replace function public.hms_receptionist_change_appointments(p_ids uuid[],p_target text,p_reason text default null)
returns table(id uuid) language plpgsql security definer set search_path = '' as $$
declare v_receptionist uuid := public.hms_receptionist_require_id(); v_item public.appointments;
    v_id uuid; v_code text; v_confirm boolean := p_target='confirmed';
begin
    if coalesce(cardinality(p_ids),0) not between 1 and 100 or array_position(p_ids,null::uuid) is not null then
        raise exception 'HMS: Vui lòng chọn từ 1 đến 100 lịch hẹn.';
    end if;
    if p_target is null or p_target not in ('confirmed','cancelled') then
        raise exception 'HMS: Thao tác lịch hẹn không hợp lệ.';
    end if;
    p_reason := btrim(coalesce(p_reason,''), E' \t\r\n');
    if not v_confirm and (p_reason='' or length(p_reason)>1000) then
        raise exception 'HMS: Vui lòng nhập lý do hủy lịch khám (tối đa 1000 ký tự).';
    end if;
    for v_id in select distinct unnest(p_ids) order by 1 loop
        v_code := 'LH-'||upper(left(v_id::text,8));
        select a.* into v_item from public.appointments a where a.id=v_id for update;
        if not found then raise exception 'HMS: Lịch hẹn % không tồn tại. Vui lòng làm mới danh sách.',v_code; end if;
        if v_item.status in ('cancelled','canceled') then
            raise exception 'HMS: Lịch hẹn % đã bị hủy. Vui lòng làm mới danh sách.',v_code;
        end if;
        if v_item.status='completed' then
            raise exception 'HMS: Lịch hẹn % đã hoàn tất. Vui lòng làm mới danh sách.',v_code;
        end if;
        if v_confirm and v_item.status='confirmed' then
            raise exception 'HMS: Lịch hẹn % đã được xác nhận trước đó. Vui lòng làm mới danh sách.',v_code;
        end if;
        if (v_confirm and v_item.status<>'pending') or (not v_confirm and v_item.status not in ('pending','confirmed')) then
            raise exception 'HMS: Trạng thái lịch hẹn % không cho phép thao tác này.',v_code;
        end if;
        if not v_confirm and exists(select 1 from public.medical_records r where r.appointment_id=v_id) then
            raise exception 'HMS: Lịch hẹn % đã có hồ sơ bệnh án và không thể hủy.',v_code;
        end if;
        update public.appointments a set status=p_target,
            confirmed_by=case when v_confirm then v_receptionist else v_item.confirmed_by end,
            cancellation_reason=case when v_confirm then null else p_reason end
        where a.id=v_id;
        insert into public.audit_logs(patient_id,changed_by,action,details)
        values(v_item.patient_id,auth.uid(),
            case when v_confirm then 'receptionist_appointment_confirmed' else 'receptionist_appointment_cancelled' end,
            jsonb_build_object('appointment_id',v_id,'before',v_item.status,'after',p_target,
                'reason',case when not v_confirm then p_reason end));
        id := v_id;
        return next;
    end loop;
end;
$$;

-- Lễ tân đi qua RPC để thực thi phân quyền, kiểm tra dữ liệu và lưu vết ngay cả khi có policy rộng.
revoke all on function public.hms_is_receptionist_account() from public,anon,authenticated;
grant execute on function public.hms_is_receptionist_account() to authenticated;
revoke all on function public.hms_receptionist_require_id() from public,anon,authenticated;
revoke all on function public.hms_receptionist_patient_input(text,date,text,text,text,text,text) from public,anon,authenticated;
revoke all on function public.hms_receptionist_phone_key(text) from public,anon,authenticated;
revoke all on function public.hms_receptionist_check_patient_phone(uuid,text) from public,anon,authenticated;
revoke all on function public.hms_receptionist_search_text(text) from public,anon,authenticated;
do $$
declare t text;
begin
    foreach t in array array['patients','doctors','doctor_schedules','appointments','medical_records','audit_logs','receptionists'] loop
        execute format('drop policy if exists hms_receptionist_rpc_only on public.%I',t);
        execute format('create policy hms_receptionist_rpc_only on public.%I as restrictive for all to authenticated using (not public.hms_is_receptionist_account()) with check (not public.hms_is_receptionist_account())',t);
    end loop;
end;
$$;

revoke all on function public.hms_receptionist_ensure_profile(),
    public.hms_receptionist_patients(integer),
    public.hms_receptionist_create_patient(text,date,text,text,text,text,text),
    public.hms_receptionist_update_patient(uuid,text,date,text,text,text,text,text),
    public.hms_receptionist_appointments(text,text,text,date,date,integer),
    public.hms_receptionist_change_appointments(uuid[],text,text) from public,anon,authenticated;
grant execute on function public.hms_receptionist_ensure_profile(),
    public.hms_receptionist_patients(integer),
    public.hms_receptionist_create_patient(text,date,text,text,text,text,text),
    public.hms_receptionist_update_patient(uuid,text,date,text,text,text,text,text),
    public.hms_receptionist_appointments(text,text,text,date,date,integer),
    public.hms_receptionist_change_appointments(uuid[],text,text) to authenticated;

notify pgrst,'reload schema';
commit;
