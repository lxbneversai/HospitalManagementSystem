-- Run after 008_admin_role_profiles.sql.
-- Admins manage the doctor's weekly availability through authenticated RPCs.
begin;

create or replace function public.hms_admin_doctor_schedules(p_doctor_id uuid)
returns table(day_of_week integer, start_time time, end_time time)
language plpgsql stable security definer set search_path = '' as $$
begin
    perform public.hms_admin_require_user();
    if p_doctor_id is null or not exists(select 1 from public.doctors d where d.id = p_doctor_id) then
        raise exception 'HMS: Không tìm thấy hồ sơ bác sĩ.';
    end if;
    return query
    select s.day_of_week, s.start_time, s.end_time
    from public.doctor_schedules s
    where s.doctor_id = p_doctor_id
    order by s.day_of_week, s.start_time;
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

revoke all on function public.hms_admin_doctor_schedules(uuid) from public, anon, authenticated;
revoke all on function public.hms_admin_save_doctor_schedules(uuid, jsonb) from public, anon, authenticated;
grant execute on function public.hms_admin_doctor_schedules(uuid) to authenticated;
grant execute on function public.hms_admin_save_doctor_schedules(uuid, jsonb) to authenticated;

notify pgrst, 'reload schema';
commit;
