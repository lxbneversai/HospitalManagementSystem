# Module Bệnh nhân

Module bổ sung cho project C# WPF .NET 8 và Supabase hiện có. Sau đăng nhập, tài khoản có `role = patient` và không bị khóa được chuyển vào giao diện Bệnh nhân. Các màn hình tài khoản của vai trò khác được giữ nguyên.

## Chạy lần đầu

1. Mở `HospitalManagementSystem.sln` bằng Visual Studio có workload **.NET desktop development**.
2. Trong Supabase SQL Editor, dùng tài khoản quản trị chạy lần lượt:
   - `database/001_client_access.sql` nếu chưa cài phần tài khoản.
   - `database/002_password_recovery.sql` nếu chưa cài kiểm tra email khôi phục mật khẩu.
   - **`database/003_patient_module.sql`** để cài module Bệnh nhân.
3. Nếu `001` và `002` đã được cài, chỉ chạy `003`. Không chạy lại `001` sau `003`, vì `001` chứa bản cũ của hàm tạo tài khoản. Nếu lỡ chạy lại `001`, chạy lại `003` ngay sau đó.
4. Chọn project `HospitalManagementSystem` làm Startup Project, nhấn **F5**.
5. Đăng ký một tài khoản thử mới. Trong Supabase, kiểm tra cùng một Auth user đã có bản ghi `user_accounts` và hồ sơ `patients` với `patients.user_id` bằng Auth user ID.
6. Đăng nhập, kiểm tra hồ sơ, đặt lịch, xem lịch và hủy lịch bằng tài khoản thử.

Script `003` sử dụng 8 bảng trong tài liệu dữ liệu của nhóm, không tự tạo lại các bảng đó. Nếu bảng hoặc cột chưa tồn tại, cần cài SQL tạo bảng của nhóm trước. Script chạy trong transaction, có thể chạy lại; không tự sửa lịch hẹn cũ, tự công bố bệnh án hay thêm dữ liệu mẫu.

Để dùng mã tuần tự cho bệnh nhân, bác sĩ, lễ tân và admin, cài đầy đủ các script `001`–`010` rồi chạy `database/011_sequential_account_codes.sql` một lần. Script này chuyển mã đang có sang dạng `BN001`, `BS001`, `LT001`, `QL001` và giữ nguyên UUID dùng để liên kết hồ sơ.

Phần đăng ký hiện có yêu cầu **Confirm email tắt** trong cấu hình Supabase Auth. Phần OTP qua email sử dụng Custom SMTP và mẫu Reset Password chứa `{{ .Token }}` như hướng dẫn trong `database/password-recovery.md`. Cấu hình SMTP được giữ trên Supabase.

## Chức năng đã có

| Màn hình | Chức năng |
|---|---|
| Trang chủ | Lời chào theo tên thật và điều hướng |
| Thông tin cá nhân | Đọc hồ sơ; sửa điện thoại, email liên hệ, địa chỉ; đổi mật khẩu sau xác minh mật khẩu hiện tại |
| Đặt lịch khám | Lọc chuyên khoa, tìm tên bác sĩ không phân biệt dấu, chọn ngày và giờ trống, nhập lý do khám |
| Lịch khám của tôi | Tìm mã hoặc bác sĩ, lọc trạng thái, xem chi tiết, hủy lịch và nhập lý do hủy |
| Lịch sử khám bệnh | Lọc chuyên khoa, xem chẩn đoán, đơn thuốc, hướng dẫn và ghi chú điều trị |
| In và PDF | In phiếu kết quả; chọn **Microsoft Print to PDF** trong hộp thoại in để lưu PDF |

Họ tên, ngày sinh, giới tính, mã bệnh nhân và tiền sử bệnh chỉ được xem. Nếu cần sửa, bệnh nhân liên hệ lễ tân. Email liên hệ trong `patients.email` không thay đổi email dùng để đăng nhập Supabase Auth.

## Quy ước tích hợp với các phần còn lại

- Giờ khám sử dụng múi giờ `Asia/Ho_Chi_Minh`. Ngày trong `doctor_schedules`: **1 = thứ Hai, 7 = Chủ nhật**.
- Mỗi lượt khám dài **30 phút**. Một ca từ 08:00 đến 10:00 sinh các giờ 08:00, 08:30, 09:00 và 09:30. Nếu nhóm đổi thời lượng, cần cập nhật hàm `hms_slot_minutes()` và dòng mô tả ở `BookingPage.xaml`.
- Bệnh nhân được đặt lịch trong **90 ngày tới**, không đặt vào thời điểm đã qua. Chỉ hiển thị giờ không trùng bác sĩ và không trùng lịch khám khác của bệnh nhân.
- Lịch mới có `status = pending`. Phần lễ tân đổi thành `confirmed` khi xác nhận; khi khám xong dùng `completed`; khi hủy dùng `cancelled`. Code vẫn đọc được trạng thái cũ `canceled`.
- Bệnh nhân được hủy lịch `pending` hoặc `confirmed` **trước thời điểm bắt đầu khám**, bắt buộc nhập lý do. Điều kiện được kiểm tra lại trên server, không chỉ ở nút giao diện.
- Bệnh án chỉ được công bố cho bệnh nhân khi **`medical_records.status = 'final'`**. Phần bác sĩ cần đặt trạng thái này khi hoàn tất. Hồ sơ `draft` được giữ kín. Nếu nhóm đã dùng mã hoàn tất khác, cần thống nhất và sửa điều kiện trong `hms_patient_records()`.
- Tài liệu giao diện có mục phòng khám nhưng database chưa có cột tương ứng; module hiện không hiển thị một số phòng tự tạo.
- Hồ sơ đăng ký mới được tạo cùng transaction với tài khoản Auth. Tài khoản cũ có metadata hợp lệ được tạo hồ sơ khi mở module. Nếu email/điện thoại đã thuộc hồ sơ do lễ tân tạo trước, hệ thống yêu cầu lễ tân xác minh rồi liên kết `patients.user_id`; không tự nhận hồ sơ chỉ dựa vào thông tin liên hệ.
- Trigger chống chồng lịch cũng áp dụng cho các thao tác ghi trực tiếp từ phần lễ tân. Hai lịch liền kề được phép; hai lịch cách nhau dưới 30 phút của cùng bác sĩ hoặc bệnh nhân bị từ chối. Không tự xử lý các bản ghi chồng lịch đã tồn tại trước khi cài script.

## Quyền dữ liệu

Module gọi các RPC `hms_patient_*`, xác định bệnh nhân từ `auth.uid()` trên server. Client không được truyền một `patient_id` tùy ý để đổi chủ hồ sơ hoặc lịch hẹn.

Script thêm policy RLS **restrictive** trên các bảng nghiệp vụ để tài khoản bệnh nhân không truy vấn trực tiếp các bảng đó, kể cả khi có policy permissive rộng từ trước. Các RPC kiểm tra lại vai trò và trạng thái khóa; chỉ trả các cột cần cho giao diện. Các vai trò bác sĩ, lễ tân và admin vẫn sử dụng policy riêng của nhóm. Nếu phần khác dùng chung tài khoản bệnh nhân để gọi bảng trực tiếp, cần chuyển phần đó sang RPC tương ứng.

Các thao tác sửa liên hệ, đặt lịch và hủy lịch ghi `audit_logs`. Không dùng secret hoặc service_role key trong ứng dụng. Cấu hình URL/publishable key tiếp tục dùng `SupabaseService.cs` và các biến môi trường đã có.

## Cấu trúc code

- `Models/Patient/PatientModels.cs`: DTO và cách hiển thị lịch, trạng thái, giờ Việt Nam.
- `Service/Patient/PatientService.cs`: gọi RPC, kiểm tra nhập liệu, đổi mật khẩu và thông báo lỗi.
- `Views/Patient/PatientShell.xaml`: thanh điều hướng, tiêu đề, thông báo và khóa thao tác khi đang tải.
- `Views/Patient/HomePage`, `ProfilePage`, `BookingPage`, `AppointmentsPage`, `HistoryPage`: mỗi màn có XAML và code-behind riêng, theo cấu trúc sẵn có của project.
- `Views/Patient/PatientUi.cs`: hộp thoại chi tiết và phiếu in có phân trang.
- `database/003_patient_module.sql`: tạo hồ sơ, quyền truy cập, xử lý lịch và công bố bệnh án.

## Kiểm tra

Chạy từ thư mục chứa solution:

```powershell
dotnet build HospitalManagementSystem.sln
dotnet run --project tests/AuthChecks
dotnet run --project tests/DatabaseChecks
dotnet run --project tests/PatientChecks
```

Các bộ kiểm tra C# dùng HTTP giả lập, không gửi email, tạo tài khoản hay sửa dữ liệu Supabase thật. Có thể render các màn hình bằng dữ liệu thử:

```powershell
dotnet run --project tests/PatientChecks -- --preview ./patient-previews
```

Bộ kiểm tra SQL sử dụng PostgreSQL cục bộ qua PGlite. Cần Node.js để chạy:

```powershell
cd tests/PatientSqlChecks
npm install
npm test
```

Bộ này dựng database riêng trong bộ nhớ để kiểm tra migration, trigger đăng ký, quyền dữ liệu, lịch trùng, hủy lịch, tài khoản khóa, bệnh án nháp và nhật ký. Việc hai yêu cầu thực sự chạy đồng thời trên Supabase cần được kiểm tra thêm sau khi cài script; bộ kiểm tra cục bộ thực hiện các tình huống tuần tự.

Sau khi cài SQL thật, dùng hai tài khoản bệnh nhân thử và một tài khoản lễ tân/bác sĩ để kiểm tra tích hợp: xác nhận lịch, hoàn tất bệnh án, tải lại phía bệnh nhân; đồng thời thử hai bệnh nhân đặt cùng một giờ. Việc gửi email OTP và lưu PDF cần kiểm tra trên cấu hình SMTP/máy in Windows của máy chạy ứng dụng.
