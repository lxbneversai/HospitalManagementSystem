# Cài chức năng tạo tài khoản nhân viên

1. Trong SQL Editor của project Supabase đang dùng, chạy `database/006_admin_create_accounts.sql` sau các script 001–005.
2. Trong Edge Functions, tạo function tên `admin-create-user`, dán mã từ `database/admin-create-user.ts` vào tệp index.ts và Deploy.
3. Tắt “Verify JWT” của function này. Function tự kiểm chứng JWT qua `auth.getUser(token)`, rồi kiểm tra role admin và is_locked trong database.
4. Function sử dụng các biến môi trường hệ thống `SUPABASE_URL` và `SUPABASE_SERVICE_ROLE_KEY` trên Supabase. Giữ secret key trong môi trường Edge Function.
5. Build ứng dụng WPF, đăng nhập bằng admin, chọn Quản lý tài khoản → Tạo tài khoản mới. Nhập email, mật khẩu hai lần, vai trò Bác sĩ/Lễ tân và thông tin nhân viên.

Khi tạo thành công, email được xác nhận bởi quản trị viên. Nhân viên có thể đăng nhập ngay bằng mật khẩu được cấp. Function tạo user Auth và trigger tạo vai trò, hồ sơ nhân viên cùng bản ghi audit trong một transaction. Nếu trùng mã, điện thoại hoặc dữ liệu hồ sơ bị từ chối, transaction Auth cũng bị hủy.

Khi mất kết nối trong lúc tạo, tải lại danh sách và tìm email vừa nhập trước khi thử lại.

Tài liệu API và xác thực:
- https://supabase.com/docs/reference/javascript/auth-admin-createuser
- https://supabase.com/docs/guides/functions/auth-legacy-jwt
