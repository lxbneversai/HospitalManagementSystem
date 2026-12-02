# Cài chức năng tạo tài khoản nhân viên

1. Trong SQL Editor của project Supabase đang dùng, chạy `database/006_admin_create_accounts.sql` sau các script 001–005, sau đó chạy `database/010_admin_staff_metadata_update.sql`. Migration 010 bổ sung trigger xử lý trường hợp Supabase ghi `app_metadata` sau khi tạo Auth user.
2. Trong Edge Functions, cập nhật function `admin-create-user` theo mã mới trong `database/admin-create-user.ts` rồi Deploy lại. Function chỉ báo tạo thành công sau khi xác nhận role và hồ sơ nhân viên đã được ghi.
3. Giữ bật “Verify JWT” (mặc định). Function tiếp tục kiểm tra token bằng `auth.getUser(token)`, sau đó kiểm tra role admin và is_locked trong database.
4. Function đọc `SUPABASE_URL` và `SUPABASE_SERVICE_ROLE_KEY` do runtime Supabase cung cấp. Không dán service-role key vào mã nguồn, WPF hoặc mục secrets; Supabase dành riêng tiền tố `SUPABASE_` cho biến hệ thống.
5. Đăng nhập ứng dụng WPF bằng admin, chọn **Quản lý tài khoản → Tạo tài khoản nhân viên**. Nhập email, mật khẩu hai lần, vai trò Bác sĩ/Lễ tân và thông tin nhân viên.

Khi tạo thành công, email được xác nhận bởi quản trị viên. Nhân viên có thể đăng nhập ngay bằng mật khẩu được cấp. Function tạo user Auth và trigger tạo vai trò, hồ sơ nhân viên cùng bản ghi audit trong một transaction. Nếu trùng mã, điện thoại hoặc dữ liệu hồ sơ bị từ chối, transaction Auth cũng bị hủy.

Khi mất kết nối trong lúc tạo, tải lại danh sách và tìm email vừa nhập trước khi thử lại.

Tài liệu API và xác thực:
- https://supabase.com/docs/reference/javascript/auth-admin-createuser
- https://supabase.com/docs/guides/functions/auth-legacy-jwt
