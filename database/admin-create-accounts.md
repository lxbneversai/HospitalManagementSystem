# Cài chức năng tạo tài khoản từ màn hình quản trị

1. Trong SQL Editor của project Supabase đang dùng, chạy `database/006_admin_create_accounts.sql` sau các script 001–005, sau đó chạy `database/010_admin_staff_metadata_update.sql`. Migration 010 bổ sung trigger xử lý trường hợp Supabase ghi `app_metadata` sau khi tạo Auth user.
2. Chạy `database/011_sequential_account_codes.sql` để bật mã nhân viên tự sinh. Chạy `database/013_admin_create_patient_accounts.sql` để kích hoạt vai trò Bệnh nhân trong form tạo tài khoản. Trong Edge Functions, cập nhật function `admin-create-user` theo mã mới trong `database/admin-create-user.ts` rồi Deploy lại. Function báo thành công sau khi xác nhận vai trò và hồ sơ đã liên kết.
3. Giữ bật “Verify JWT” (mặc định). Function tiếp tục kiểm tra token bằng `auth.getUser(token)`, sau đó kiểm tra role admin và is_locked trong database.
4. Function đọc `SUPABASE_URL` và `SUPABASE_SERVICE_ROLE_KEY` do runtime Supabase cung cấp. Không dán service-role key vào mã nguồn, WPF hoặc mục secrets; Supabase dành riêng tiền tố `SUPABASE_` cho biến hệ thống.
5. Đăng nhập ứng dụng WPF bằng admin, chọn **Quản lý tài khoản → Tạo tài khoản nhân viên**. Chọn Bác sĩ, Lễ tân hoặc Bệnh nhân và điền thông tin. Với vai trò Bệnh nhân, nhập thêm ngày sinh theo `dd/MM/yyyy` và giới tính. Cơ sở dữ liệu tự cấp mã hồ sơ `BS…`, `LT…` hoặc `BN…` khi lưu.

Khi tạo thành công, tài khoản có thể đăng nhập ngay bằng email và mật khẩu được cấp. Supabase tạo tài khoản Auth, vai trò, hồ sơ liên kết và bản ghi audit trong một transaction. Nếu cơ sở dữ liệu từ chối dữ liệu hồ sơ hoặc phát hiện trùng, transaction Auth cũng bị hủy.

Khi mất kết nối trong lúc tạo, tải lại danh sách và tìm email vừa nhập trước khi thử lại.

Tài liệu API và xác thực:
- https://supabase.com/docs/reference/javascript/auth-admin-createuser
- https://supabase.com/docs/guides/functions/auth-legacy-jwt
