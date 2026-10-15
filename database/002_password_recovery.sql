-- Chạy bằng tài khoản quản trị trong Supabase SQL Editor, sau 001_client_access.sql.
-- Kiểm tra email trước khi gửi OTP; không tạo bảng hoặc thay đổi dữ liệu tài khoản.
begin;

create or replace function public.hms_password_recovery_account_exists(p_email text)
returns boolean
language sql
stable
security definer
set search_path = ''
as $$
    -- Email thuộc Supabase Auth; user_accounts xác nhận tài khoản đã có trong hệ thống bệnh viện.
    -- Chỉ trả boolean cho một email cụ thể, không trả id, email, vai trò hay dữ liệu bệnh nhân.
    select exists (
        select 1
        from auth.users as u
        inner join public.user_accounts as a on a.id = u.id
        where lower(u.email) = lower(btrim(p_email))
          and u.deleted_at is null
          and p_email is not null
          and length(btrim(p_email)) between 3 and 254
    );
$$;

-- Đặt chủ sở hữu cố định; function cần đọc auth.users nhưng app không được cấp quyền đọc bảng đó.
alter function public.hms_password_recovery_account_exists(text) owner to postgres;
revoke all on function public.hms_password_recovery_account_exists(text) from public, anon, authenticated;
grant usage on schema public to anon, authenticated;
grant execute on function public.hms_password_recovery_account_exists(text) to anon, authenticated;

comment on function public.hms_password_recovery_account_exists(text) is
    'Kiểm tra email Auth có dòng user_accounts để khôi phục mật khẩu; chỉ trả boolean.';

notify pgrst, 'reload schema';
commit;
