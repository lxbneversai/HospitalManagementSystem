# Kết nối bảng tài khoản

Tài liệu này mô tả phần tài khoản dùng `public.user_accounts`, gồm `id`, `role`, `is_locked`, `created_at`. Module Bệnh nhân bổ sung sử dụng script `003_patient_module.sql`; xem [hướng dẫn module Bệnh nhân](../PATIENT_MODULE.md) trước khi cài hoặc chạy lại các script.

## Cài đặt trên Supabase

1. Mở project Supabase đã có các bảng trong `Hospital_Database_Nhom13.docx`, gồm `user_accounts`, `doctors`, `doctor_schedules`, `appointments`, `patients`, `medical_records` và `audit_logs`.
2. Chạy `database/001_client_access.sql` trong **SQL Editor** bằng tài khoản quản trị. Script chỉ cấu hình bảng tài khoản, quyền đọc và trigger đăng ký. Nếu bảng có policy riêng của nhóm, script dừng để nhóm hợp nhất quyền trước.
   Để kiểm tra email trước khi gửi OTP quên mật khẩu, chạy thêm `database/002_password_recovery.sql`; xem [hướng dẫn khôi phục mật khẩu](password-recovery.md).
3. Chạy app, đăng ký rồi xác nhận email nếu được yêu cầu. Trong **Table Editor → user_accounts**, dòng mới phải có `id` trùng Auth user, `role = patient`, `is_locked = false` và `created_at` do database sinh.
4. Đăng nhập: app đọc tài khoản đó và hiển thị **Vai trò: Bệnh nhân**, **Trạng thái: Đang hoạt động**. Nút **Tải lại tài khoản** đọc lại từ database.

5. Với tài khoản bác sĩ đã được quản trị viên gán `role = doctor` và liên kết `doctors.user_id` với `auth.users.id`, chạy `database/004_doctor_module.sql` sau script `003`. Tài khoản bác sĩ chỉ đọc lịch khám được phân công; các thao tác hồ sơ bệnh án và cập nhật liên hệ bệnh nhân được ghi vào `audit_logs`.
6. Chạy [`005_receptionist_module.sql`](005_receptionist_module.sql) sau script `004` để bật nghiệp vụ lễ tân. Sau khi gán role và liên kết hồ sơ, lễ tân có thể quản lý hồ sơ bệnh nhân, tra cứu lịch khám, xác nhận lịch chờ và hủy lịch kèm lý do. Xác nhận và hủy hàng loạt hỗ trợ tối đa 100 lịch mỗi lần. Nếu một lịch trong nhóm đã đổi trạng thái hoặc không thể xử lý, toàn bộ lần thao tác được hoàn tác.
7. Chạy `database/005_admin_module.sql` để bật trang tổng quan và quản lý hồ sơ bác sĩ/lễ tân.
8. Chạy `database/006_admin_create_accounts.sql`, `database/010_admin_staff_metadata_update.sql`, `database/007_admin_account_permissions.sql` và `database/008_admin_role_profiles.sql` theo thứ tự để bật tạo tài khoản nhân viên và gán hồ sơ/vai trò.
9. Chạy `database/009_admin_doctor_schedules.sql` để bật quản lý lịch làm việc bác sĩ.
10. Chạy `database/011_sequential_account_codes.sql` một lần để đổi mã hiện có và bật tự cấp mã `BN001`, `BS001`, `LT001`, `QL001`. Mã UUID liên kết nội bộ không đổi.
11. Chạy [`012_admin_patient_role_profiles.sql`](012_admin_patient_role_profiles.sql) để liên kết hồ sơ khi phân quyền Bệnh nhân. Chạy [`013_admin_create_patient_accounts.sql`](013_admin_create_patient_accounts.sql) để Admin tạo tài khoản và hồ sơ Bệnh nhân cùng lúc.
12. Chạy [`014_role_workflow_fixes.sql`](014_role_workflow_fixes.sql) để đồng bộ quy tắc đặt và xác nhận lịch, bảo vệ bệnh án hoàn tất và ngăn ghi đè hồ sơ bệnh nhân. Cập nhật ứng dụng WPF cùng đợt để Lễ tân tiếp tục sửa được hồ sơ qua RPC yêu cầu dữ liệu đối chiếu.
13. Chạy [`015_lab1_role_and_overview_fixes.sql`](015_lab1_role_and_overview_fixes.sql) để bật số liệu tổng quan Lễ tân và cập nhật phân quyền liên kết hồ sơ Bệnh nhân, Bác sĩ, Lễ tân.
14. Chạy [`016_lab1_lookup_and_staff_contacts.sql`](016_lab1_lookup_and_staff_contacts.sql) để tìm theo mã lịch `LH-…` và chặn trùng số điện thoại, email lễ tân. Nếu migration báo đã có dữ liệu trùng, đối chiếu hồ sơ trước khi chạy lại.
15. Triển khai Edge Function `admin-create-user` theo [hướng dẫn tạo tài khoản](admin-create-accounts.md). Xem thêm [hướng dẫn module Admin](../ADMIN_MODULE.md).

Trigger chạy ngay khi Supabase Auth tạo user, kể cả khi chưa có session vì đang chờ xác nhận email. `role` và `is_locked` được gán cố định trên server, không lấy từ form hoặc Auth metadata. Thêm account và tạo Auth user nằm trong cùng transaction. Nếu trigger lỗi, việc đăng ký cũng bị rollback; kiểm tra SQL/Database logs khi Auth báo lỗi lưu user.

Script cũng bổ sung dòng tài khoản còn thiếu cho các Auth user cũ với role mặc định `patient`. Tài khoản đã có giữ nguyên vai trò và trạng thái khóa. Bác sĩ/lễ tân/admin được quản trị viên gán vai trò trên server, không tự chọn lúc đăng ký.

Nếu database đã có trigger khác trên `auth.users` cũng thêm `user_accounts`, cần hợp nhất và giữ một trigger tạo tài khoản để tránh INSERT trùng. Script này không tự xóa trigger của nhóm. Chạy lại script không nhân đôi trigger do nó thay đúng trigger `hms_auth_user_account`.

## Phần code

- `Models/UserAccount.cs`: ánh xạ các cột tài khoản, gồm mã admin tùy chọn. UUID dùng `Guid`, TIMESTAMPTZ dùng `DateTimeOffset?`.
- `Service/Database/SupabaseService.cs`: khởi tạo một client dùng chung cho Auth và Data API.
- `Service/Auth/AuthenticationService.cs`: đăng ký/đăng nhập qua Supabase Auth. Thông tin cá nhân được gửi trong Auth metadata; sau khi cài script `003`, trigger dùng metadata để tạo hồ sơ `patients` trong cùng transaction đăng ký.
- `Service/Auth/PasswordRecoveryService.cs`: khôi phục mật khẩu bằng email OTP; xem [cấu hình và ghi chú xử lý](password-recovery.md).
- `Service/Accounts/UserAccountService.cs`: chỉ đọc tài khoản có `id` bằng Auth user đang đăng nhập. App không tự INSERT hay UPDATE `user_accounts`.

```csharp
// Gọi trong sự kiện async, sau khi đăng nhập.
try
{
    var account = await UserAccountService.Default.GetCurrentAsync();
    // account.Role: patient / doctor / receptionist / admin.
    // account.IsLocked: trạng thái khóa do server quản lý.
}
catch (Exception ex)
{
    MessageBox.Show(DatabaseErrors.GetMessage(ex));
}
```

RLS chỉ cho người đăng nhập đọc dòng của chính mình, không cấp quyền tự thay đổi role/is_locked. Cột `is_locked` hiện được đọc và hiển thị; chưa triển khai việc ban user ở Supabase Auth.

## Kiểm tra

```powershell
dotnet build HospitalManagementSystem.sln
dotnet run --project tests/DatabaseChecks
# Chỉ kiểm tra user_accounts bằng limit=0, không lấy bản ghi tài khoản.
dotnet run --project tests/DatabaseChecks -- --live
```

Bộ kiểm tra mặc định dùng HTTP giả lập với SDK thật để kiểm tra bắt buộc đăng nhập, lọc theo Auth user id, gửi access token, đọc role/is_locked/created_at và xử lý lỗi RLS. Không tạo tài khoản hoặc sửa database thật. Trigger/SQL cần được kiểm chứng trên Supabase sau khi quản trị viên chạy script.

`--live` dùng publishable key và chưa đăng nhập, nên bị từ chối truy cập là kết quả mong đợi với cấu hình này. Sau đăng nhập, `UserAccountService.Default.GetCurrentAsync()` mới xác nhận đọc được dòng của tài khoản hiện tại. Kết quả `limit=0` không chứng minh quyền đọc trên từng dòng.

Có thể đổi project qua biến môi trường `SUPABASE_URL` và `SUPABASE_PUBLISHABLE_KEY`; mặc định giữ cấu hình hiện có. Không đưa secret/service_role key vào WPF. App hiện không lưu session ra ổ đĩa.

Nguồn kỹ thuật: [Supabase Auth user data và trigger](https://supabase.com/docs/guides/auth/managing-user-data), [Row Level Security](https://supabase.com/docs/guides/database/postgres/row-level-security).
