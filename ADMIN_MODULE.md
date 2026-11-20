# Module Admin

Giao diện admin gồm trang tổng quan, quản lý tài khoản, bác sĩ và lễ tân. Các màn hình dùng dữ liệu Supabase hiện có, không tạo thêm bảng. Quản lý hồ sơ bác sĩ/lễ tân hỗ trợ tìm kiếm, thêm, xem, cập nhật; chỉ xóa hồ sơ chưa gắn tài khoản và chưa có dữ liệu lịch khám liên quan. Thay đổi vai trò/tài khoản và hồ sơ nhân viên được ghi vào `audit_logs`.

## Cài đặt

1. Trong Supabase SQL Editor, chạy `database/005_admin_module.sql` sau các script `001` đến `004` và sau khi nhóm đã tạo đủ 8 bảng.
2. Gán `role = 'admin'` cho tài khoản được chọn trong `user_accounts` bằng Supabase Table Editor. Chỉ người đang quản lý project Supabase mới được cấp quyền admin lần đầu.
3. Đăng nhập lại ứng dụng. Tài khoản admin chưa bị khóa sẽ vào giao diện Quản trị viên.

Ứng dụng WPF chỉ dùng publishable key. RPC xác thực `auth.uid()`, vai trò admin và trạng thái khóa trên server trước mỗi thao tác. Giao diện không tạo trực tiếp người dùng trong Supabase Auth; hãy tạo tài khoản đăng nhập qua Supabase Auth/app trước. Để đổi vai trò sang bác sĩ/lễ tân, trước đó cần liên kết `user_id` ở hồ sơ tương ứng. Vai trò patient yêu cầu hồ sơ bệnh nhân đã liên kết. Admin hiện tại và admin hoạt động cuối cùng không thể tự khóa hoặc hạ quyền.

Hồ sơ bác sĩ có lịch làm việc hoặc lịch khám, và hồ sơ lễ tân đã xác nhận lịch, được giữ lại để bảo toàn khóa ngoại; RPC từ chối xóa các hồ sơ đó.
