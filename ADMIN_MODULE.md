# Module Admin

Giao diện admin gồm trang tổng quan, quản lý tài khoản, bác sĩ và lễ tân. Admin tạo tài khoản đăng nhập cho bác sĩ/lễ tân, gán vai trò, khóa/mở khóa tài khoản, và quản lý hồ sơ nhân viên. Hồ sơ bác sĩ có chức năng quản lý lịch làm việc theo thứ trong tuần và các khung giờ. Thay đổi vai trò/tài khoản, hồ sơ và lịch làm việc được ghi vào `audit_logs`.

## Cài đặt

1. Trong Supabase SQL Editor, chạy các script `001` đến `005` theo thứ tự, sau khi nhóm đã tạo đủ 8 bảng nghiệp vụ.
2. Chạy `006_admin_create_accounts.sql`, `010_admin_staff_metadata_update.sql`, `007_admin_account_permissions.sql` và `008_admin_role_profiles.sql` theo thứ tự.
3. Chạy `database/009_admin_doctor_schedules.sql` để bật quản lý lịch làm việc bác sĩ.
4. Chạy `database/011_sequential_account_codes.sql` để đổi mã hiện có và bật cấp mã tự động; sau đó triển khai function `admin-create-user` bằng mã `database/admin-create-user.ts`. Xem [cấu hình tạo tài khoản](database/admin-create-accounts.md). Function dùng biến hệ thống Supabase ở phía server; không đưa service-role key vào WPF.
5. Gán `role = 'admin'` cho tài khoản được chọn trong `user_accounts` bằng Supabase Table Editor. Chỉ người đang quản lý project Supabase mới được cấp quyền admin lần đầu.
6. Đăng nhập lại ứng dụng. Tài khoản admin chưa bị khóa sẽ vào giao diện Quản trị viên.

Ứng dụng WPF chỉ dùng publishable key. RPC xác thực `auth.uid()`, vai trò admin và trạng thái khóa trên server trước mỗi thao tác. Tài khoản nhân viên được tạo qua Edge Function đã xác thực admin; trigger SQL tạo tài khoản, hồ sơ và nhật ký trong cùng transaction. Admin cũng có thể gán tài khoản đã tồn tại vào hồ sơ nhân viên. Vai trò patient yêu cầu hồ sơ bệnh nhân đã liên kết. Admin hiện tại và admin hoạt động cuối cùng không thể tự khóa hoặc hạ quyền.

Để gán vai trò Bệnh nhân, chạy thêm [012_admin_patient_role_profiles.sql](database/012_admin_patient_role_profiles.sql) sau các script Admin hiện có. Trong **Quản lý tài khoản → Phân quyền**, chọn **Bệnh nhân** rồi đối chiếu mã và họ tên trước khi chọn hồ sơ chưa liên kết. Nếu tài khoản đã có hồ sơ, hệ thống dùng lại liên kết đó. **Lưu quyền** liên kết hồ sơ và đổi vai trò cùng một lần.

Lịch bác sĩ dùng quy ước ISO: Thứ Hai = 1 đến Chủ Nhật = 7. Có thể khai báo nhiều khung giờ mỗi ngày; khung giờ phải kết thúc sau giờ bắt đầu và không được chồng lấn. Hồ sơ bác sĩ có lịch làm việc hoặc lịch khám, và hồ sơ lễ tân đã xác nhận lịch, được giữ lại để bảo toàn khóa ngoại; RPC từ chối xóa các hồ sơ đó.
