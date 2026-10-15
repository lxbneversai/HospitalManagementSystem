using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.Views.Auth;

/// <summary>
/// Thu thập thông tin bệnh nhân, kiểm tra biểu mẫu và gửi yêu cầu đăng ký qua dịch vụ Auth.
/// </summary>
public partial class RegisterView : UserControl
{
    private bool _busy;
    // Hai tham số lần lượt là email điền sẵn và thông báo cần hiện ở màn đăng nhập.
    public event Action<string, string>? LoginRequested;

    public RegisterView()
    {
        InitializeComponent();
        // Không cho chọn ngày sinh trong tương lai từ lịch.
        BirthDateInput.DisplayDateEnd = DateTime.Today;
    }

    private void View_Loaded(object sender, RoutedEventArgs e) => NameInput.Focus();

    private void BirthDate_ValidationError(object? sender, DatePickerDateValidationErrorEventArgs e)
    {
        // Hiện lỗi trên form thay vì để DatePicker ném ngoại lệ khi nhập ngày sai.
        e.ThrowException = false;
        StatusText.Text = "Ngày sinh không hợp lệ. Vui lòng nhập theo định dạng dd/MM/yyyy.";
    }

    // Trả thêm ngày sinh đã phân tích và số điện thoại đã chuẩn hóa để gửi cho dịch vụ.
    // Dừng ở lỗi đầu tiên, đưa con trỏ về trường cần sửa.
    private bool Validate(out DateTime birthDate, out string phone)
    {
        birthDate = default;
        phone = AuthValidation.NormalizePhone(PhoneInput.Text);
        if (string.IsNullOrWhiteSpace(NameInput.Text)) return Invalid("Vui lòng nhập họ và tên.", NameInput);
        // Đọc ngày theo văn hóa Việt Nam; loại ngày tương lai và ngày cách đây hơn 130 năm.
        if (!DateTime.TryParse(BirthDateInput.Text, CultureInfo.GetCultureInfo("vi-VN"), DateTimeStyles.None, out birthDate)
            || birthDate.Date > DateTime.Today || birthDate.Date < DateTime.Today.AddYears(-130))
            return Invalid("Vui lòng nhập ngày sinh hợp lệ (dd/MM/yyyy), không lớn hơn hôm nay.", BirthDateInput);
        if (GenderInput.SelectedItem is not ComboBoxItem selectedGender
            || !AuthValidation.IsGender(selectedGender.Content?.ToString()))
            return Invalid("Vui lòng chọn giới tính Nam hoặc Nữ.", GenderInput);
        if (!AuthValidation.IsPhone(phone)) return Invalid("Số điện thoại không hợp lệ. Ví dụ: 0912345678 hoặc +84912345678.", PhoneInput);
        if (!AuthValidation.IsEmail(EmailInput.Text.Trim())) return Invalid("Vui lòng nhập địa chỉ email hợp lệ.", EmailInput);
        if (PasswordInput.Password.Length < 8)
        {
            StatusText.Text = "Mật khẩu phải có ít nhất 8 ký tự.";
            PasswordInput.FocusInput();
            return false;
        }
        // So sánh nguyên văn để giữ nguyên cả chữ hoa, chữ thường và khoảng trắng trong mật khẩu.
        if (PasswordInput.Password != ConfirmInput.Password)
        {
            StatusText.Text = "Mật khẩu xác nhận không khớp.";
            ConfirmInput.FocusInput();
            return false;
        }
        return true;
    }

    private bool Invalid(string message, Control input)
    {
        StatusText.Text = message;
        input.Focus();
        return false;
    }

    private async void Submit_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        StatusText.Text = "";
        if (!Validate(out var birthDate, out var phone)) return;
        var email = EmailInput.Text.Trim();
        SetBusy(true);
        try
        {
            await AuthenticationService.RegisterAsync(NameInput.Text.Trim(), birthDate,
                ((ComboBoxItem)GenderInput.SelectedItem).Content.ToString()!, phone, email, PasswordInput.Password);
            PasswordInput.Clear();
            ConfirmInput.Clear();
            // Quay về đăng nhập, giữ sẵn email và yêu cầu người dùng tự nhập lại mật khẩu.
            LoginRequested?.Invoke(email, "Đăng ký thành công. Vui lòng đăng nhập để tiếp tục.");
        }
        catch (Exception ex) { StatusText.Text = AuthenticationService.GetErrorMessage(ex); }
        finally { SetBusy(false); }
    }

    // Tránh người dùng sửa dữ liệu hoặc gửi đăng ký nhiều lần khi đang chờ phản hồi.
    private void SetBusy(bool busy)
    {
        _busy = busy;
        FieldsPanel.IsEnabled = SubmitButton.IsEnabled = LoginButton.IsEnabled = !busy;
        SubmitButton.Content = busy ? "Đang tạo tài khoản..." : "Đăng ký";
    }

    // Chỉ chuyển email sang màn đăng nhập; xóa cả hai ô mật khẩu trước khi rời màn hình.
    private void Login_Click(object sender, RoutedEventArgs e)
    {
        PasswordInput.Clear();
        ConfirmInput.Clear();
        LoginRequested?.Invoke(EmailInput.Text.Trim(), "");
    }
}
