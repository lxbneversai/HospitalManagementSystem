-- Chạy một lần trong Supabase SQL Editor với tài khoản quản trị.
-- Chỉ sử dụng bảng public.user_accounts đã có theo tài liệu, không tạo bảng mới.
-- Khi đăng ký: auth.users.id -> user_accounts.id, role='patient', is_locked=false.
begin;

-- Không tự thay đổi policy riêng của nhóm. Nếu có, cần hợp nhất quyền trước khi chạy.
do $$
begin
    if exists (
        select 1 from pg_policies
        where schemaname = 'public' and tablename = 'user_accounts'
          and policyname <> 'hms_client_account_self'
    ) then
        raise exception 'user_accounts đã có policy riêng. Hợp nhất policy trước khi chạy script này.';
    end if;
end;
$$;

alter table public.user_accounts alter column role set default 'patient';
alter table public.user_accounts alter column is_locked set default false;
alter table public.user_accounts enable row level security;

-- App chỉ được đọc tài khoản của mình. Không cho tự đổi role hoặc mở khóa tài khoản.
-- INSERT do trigger server thực hiện, không phụ thuộc session của người mới đăng ký.
revoke all on public.user_accounts from public, anon, authenticated;
grant usage on schema public to authenticated;
grant select on public.user_accounts to authenticated;

drop policy if exists hms_client_account_self on public.user_accounts;
create policy hms_client_account_self on public.user_accounts
    for select to authenticated using (id = (select auth.uid()));

-- Trigger chạy cùng transaction tạo Auth user: nếu tạo account lỗi thì đăng ký cũng lỗi,
-- tránh trường hợp báo đăng ký thành công nhưng thiếu dòng user_accounts.
-- Không lấy role/is_locked từ metadata do người dùng có thể tự gửi hoặc sửa metadata.
create or replace function public.hms_create_user_account()
returns trigger language plpgsql security definer set search_path = ''
as $$
begin
    insert into public.user_accounts (id, role, is_locked)
    values (new.id, 'patient', false);
    return new;
end;
$$;
revoke all on function public.hms_create_user_account() from public, anon, authenticated;

drop trigger if exists hms_auth_user_account on auth.users;
create trigger hms_auth_user_account
    after insert on auth.users
    for each row execute function public.hms_create_user_account();

-- Bổ sung account còn thiếu cho Auth user đã đăng ký trước khi cài trigger.
-- Dòng đã có giữ nguyên role/is_locked/created_at, kể cả tài khoản bác sĩ hoặc admin.
insert into public.user_accounts (id, role, is_locked)
select id, 'patient', false from auth.users
on conflict (id) do nothing;

notify pgrst, 'reload schema';
commit;
