# Hospital Management System

Ứng dụng desktop quản lý bệnh viện, xây dựng bằng **C# / WPF trên .NET 8** và dùng **Supabase** cho đăng nhập, dữ liệu và phân quyền.

## Tổng quan

Ứng dụng có các khu vực theo vai trò:

- **Bệnh nhân:** cập nhật thông tin liên hệ, tìm bác sĩ và đặt lịch, xem hoặc hủy lịch, xem lịch sử khám và in phiếu kết quả.
- **Bác sĩ:** xem lịch khám được phân công, tra cứu bệnh nhân và cập nhật hồ sơ khám bệnh.
- **Lễ tân:** quản lý hồ sơ bệnh nhân, tra cứu lịch, xác nhận hoặc hủy lịch hẹn.
- **Quản trị viên:** quản lý tài khoản và hồ sơ nhân viên, phân quyền, khóa tài khoản và thiết lập lịch làm việc bác sĩ.

Ứng dụng kết nối tới dịch vụ Supabase của project. Cơ sở dữ liệu và quyền truy cập được quản trị ở phía Supabase.

## Cài đặt trên Windows

1. Mở trang [Releases](https://github.com/lxbneversai/HospitalManagementSystem/releases/latest) của project.
2. Tải file **`HospitalManagementSystem-Setup-x64.exe`** trong bản phát hành mới nhất.
3. Mở file vừa tải và làm theo các bước trong cửa sổ cài đặt.
4. Mở **Hospital Management System** từ Start Menu hoặc shortcut trên Desktop.

Bộ cài đã kèm .NET cần thiết, nên không cần cài Visual Studio, .NET SDK hoặc clone mã nguồn. Máy tính cần Windows 64-bit và kết nối Internet để dùng ứng dụng.

> Nếu trang Releases chưa có bản phát hành hoặc file setup, maintainer cần tạo và publish một GitHub Release trước. Workflow sẽ tự tạo bộ cài và đính kèm vào release đó.

## Tài liệu dự án

- [Cài đặt và chức năng module Bệnh nhân](PATIENT_MODULE.md)
- [Cài đặt và chức năng module Admin](ADMIN_MODULE.md)
- [Hướng dẫn các script database](database/README.md)
- [Cấu hình khôi phục mật khẩu](database/password-recovery.md)
- [Cấu hình tạo tài khoản nhân viên](database/admin-create-accounts.md)

## Đóng gói bản phát hành

Khi maintainer publish một GitHub Release, workflow [release-installer.yml](.github/workflows/release-installer.yml) sẽ build ứng dụng Windows 64-bit và đính kèm file cài đặt vào release. Cấu hình bộ cài nằm trong [installer/HospitalManagementSystem.iss](installer/HospitalManagementSystem.iss).

Nếu cần chạy từ mã nguồn để phát triển, mở `HospitalManagementSystem.sln` bằng Visual Studio 2022 với workload **.NET desktop development**. Cài đặt database cho môi trường phát triển theo [database/README.md](database/README.md).
