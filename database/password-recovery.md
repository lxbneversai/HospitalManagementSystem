# Khôi phục mật khẩu qua email OTP

Luồng trong ứng dụng: **Quên mật khẩu → nhập email → kiểm tra tài khoản trong DB → gửi và nhập OTP → nhập và xác nhận mật khẩu mới → đăng nhập**.

## Cấu hình Supabase

- Chạy `database/002_password_recovery.sql` trong **Supabase → SQL Editor**, sau khi đã cài `001_client_access.sql`. Script tạo RPC `hms_password_recovery_account_exists(p_email)` trả boolean. App sẽ chặn gửi mã nếu chưa cài RPC hoặc kiểm tra DB bị lỗi.
- Cấu hình **Custom SMTP** với địa chỉ gửi và tên hiển thị của hệ thống. Mật khẩu SMTP chỉ lưu trên Supabase; không thêm vào mã WPF, file cấu hình dự án hoặc Git.
- Trong mẫu email **Reset Password**, dùng `{{ .Token }}` để hiển thị mã OTP thay cho đường liên kết. Không sửa nhầm mẫu Magic Link hay Confirm Signup.
- Màn hình hiện dùng OTP 6 chữ số mặc định. Thời hạn mã và giới hạn gửi được quản lý trên Supabase. Nếu đổi độ dài OTP trên server, cần cập nhật `AuthValidation.IsRecoveryOtp` và `OtpInput` tương ứng.
- Không cần tạo bảng OTP hoặc thay đổi bảng `user_accounts`.

Mẫu nội dung email có thể dùng:

```html
<h2>Hệ thống Quản lý Bệnh viện</h2>
<p>Mã đặt lại mật khẩu của bạn:</p>
<p style="font-size: 28px; font-weight: bold;">{{ .Token }}</p>
<p>Nhập mã trong ứng dụng để đặt mật khẩu mới. Không chia sẻ mã với người khác.</p>
<p>Nếu bạn không yêu cầu đặt lại mật khẩu, hãy bỏ qua email này.</p>
```

## Ghi chú xử lý

- `PasswordRecoveryAccountService` gọi RPC kiểm tra email trong `auth.users` có dòng tương ứng trong `public.user_accounts`, bỏ qua Auth user đã bị xóa mềm. So sánh email không phân biệt chữ hoa/thường, bỏ khoảng trắng hai đầu. RPC chỉ trả true/false, không cấp quyền đọc bảng hoặc danh sách email cho app.
- `PasswordRecoveryService` kiểm tra tồn tại trước mỗi lần gửi đầu/gửi lại. Nếu không tồn tại, hiện **Email chưa được đăng ký trong hệ thống**, không gọi gửi mail và không chuyển sang nhập OTP. Mất kết nối, thiếu RPC hoặc phản hồi sai định dạng cũng chặn gửi; không suy ra là email không tồn tại.
- Sau kiểm tra tài khoản, dịch vụ dùng API stateless của SDK: `/recover` gửi mã, `/verify` xác thực với `type=recovery`, `/user` cập nhật mật khẩu bằng token được cấp. Chỉ cho phép cập nhật sau khi xác thực thành công.
- Phiên khôi phục nằm trong bộ nhớ riêng, không được gán vào client đăng nhập chính, không được lưu ra ổ đĩa và không được tự làm mới.
- Khi hoàn tất hoặc quay lại, xóa phiên trong bộ nhớ và cố gắng thu hồi riêng phiên đó bằng `scope=local`. Nếu mạng lỗi lúc thu hồi, token đã bị bỏ khỏi ứng dụng; việc thu hồi trên server có thể chưa hoàn tất.
- Mật khẩu mới cần ít nhất 8 ký tự và hai ô nhập phải trùng nhau. Chính sách mật khẩu trên Supabase vẫn được áp dụng.
- Nút gửi lại chờ 60 giây sau yêu cầu được chấp nhận. Đây là hỗ trợ giao diện; giới hạn bảo mật thực tế do server áp dụng.
- Gửi lại thất bại không làm mất khả năng nhập mã trước đó; server quyết định mã còn hiệu lực hay không.
- Tài khoản có thể bị xóa sau bước kiểm tra; Supabase Auth vẫn xác thực OTP và quyền đổi mật khẩu ở các bước tiếp theo.

## Kiểm tra

```powershell
dotnet build HospitalManagementSystem.sln
dotnet run --project tests/AuthChecks
```

Bộ kiểm tra dùng HTTP giả lập, không gửi email hoặc đổi mật khẩu trên tài khoản thật. Sau khi cài SQL, thử email chưa có: phải báo chưa đăng ký và giữ nguyên màn hình nhập email. Kiểm tra tiếp bằng một tài khoản thử đã đăng ký: nhận email, thử mã sai, nhập mã đúng, thử xác nhận mật khẩu không khớp, đặt mật khẩu mới rồi đăng nhập lại. Thử thêm gửi lại mã và hủy ở bước nhập mật khẩu mới. SQL cần được chạy và kiểm chứng trên Supabase thực tế.

Nguồn: [Email templates](https://supabase.com/docs/guides/auth/auth-email-templates), [Custom SMTP](https://supabase.com/docs/guides/auth/auth-smtp), [C# Verify OTP](https://supabase.com/docs/reference/csharp/auth-verifyotp), [C# Update user](https://supabase.com/docs/reference/csharp/auth-updateuser).
