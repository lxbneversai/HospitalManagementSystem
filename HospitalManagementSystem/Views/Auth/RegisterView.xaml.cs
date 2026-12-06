using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.Views.Auth;

/// <summary>
/// Thu thập thông tin bệnh nhân, kiểm tra biểu mẫu và gửi yêu cầu đăng ký qua dịch vụ Auth.
/// </summary>
public partial class RegisterView : UserControl
{
    private bool _busy;
    private static readonly CultureInfo BirthDateCulture = CultureInfo.GetCultureInfo("vi-VN");
    private static readonly string[] BirthDateFormats = ["d/M/yyyy", "dd/M/yyyy", "d/MM/yyyy", "dd/MM/yyyy"];
    // Hai tham số lần lượt là email điền sẵn và thông báo cần hiện ở màn đăng nhập.
    public event Action<string, string>? LoginRequested;

    public RegisterView()
    {
        InitializeComponent();
        // Không cho chọn ngày sinh trong tương lai từ lịch.
        BirthCalendar.DisplayDateEnd = DateTime.Today;
    }

    private void View_Loaded(object sender, RoutedEventArgs e) => NameInput.Focus();

    private void BirthCalendar_Click(object sender, RoutedEventArgs e)
    {
        BirthCalendar.SelectedDate = null;
        BirthCalendar.DisplayDate = TryReadBirthDate(out var date) && date <= DateTime.Today ? date : DateTime.Today;
        BirthCalendarPopup.IsOpen = true;
        BirthCalendar.Focus();
    }

    private void BirthCalendar_Changed(object? sender, SelectionChangedEventArgs e)
    {
        if (BirthCalendar.SelectedDate is not DateTime date) return;
        BirthDateInput.Text = date.ToString("dd/MM/yyyy", BirthDateCulture);
        BirthCalendarPopup.IsOpen = false;
        BirthDateInput.Focus();
        StatusText.Text = "";
    }

    private void BirthCalendar_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        BirthCalendarPopup.IsOpen = false;
        BirthDateInput.Focus();
        e.Handled = true;
    }

    private bool TryReadBirthDate(out DateTime date) => DateTime.TryParseExact(
        BirthDateInput.Text.Trim(), BirthDateFormats, BirthDateCulture, DateTimeStyles.None, out date);

    // Trả thêm ngày sinh đã phân tích và số điện thoại đã chuẩn hóa để gửi cho dịch vụ.
    // Dừng ở lỗi đầu tiên, đưa con trỏ về trường cần sửa.
    private bool Validate(out DateTime birthDate, out string phone)
    {
        birthDate = default;
        phone = AuthValidation.NormalizePhone(PhoneInput.Text);
        if (!AuthValidation.IsRequiredText(NameInput.Text)) return Invalid("Vui lòng nhập họ và tên.", NameInput);
        // Đọc ngày theo văn hóa Việt Nam và báo riêng từng giới hạn ngày sinh.
        if (!TryReadBirthDate(out birthDate))
            return Invalid("Vui lòng nhập ngày sinh hợp lệ theo định dạng dd/MM/yyyy.", BirthDateInput);
        if (birthDate.Date > DateTime.Today)
            return Invalid("Ngày sinh không được lớn hơn hôm nay.", BirthDateInput);
        var earliestBirthDate = DateTime.Today.AddYears(-130);
        if (birthDate.Date < earliestBirthDate)
            return Invalid($"Tuổi đăng ký tối đa là 130 năm. Vui lòng nhập ngày sinh từ {earliestBirthDate:dd/MM/yyyy} trở đi.", BirthDateInput);
        if (GenderInput.SelectedItem is not ComboBoxItem selectedGender
            || !AuthValidation.IsGender(selectedGender.Content?.ToString()))
            return Invalid("Vui lòng chọn giới tính Nam hoặc Nữ.", GenderInput);
        if (!AuthValidation.IsPhone(phone)) return Invalid("Số điện thoại không hợp lệ. Ví dụ: 0912345678 hoặc +84912345678.", PhoneInput);
        if (!AuthValidation.IsEmail(EmailInput.Text.Trim())) return Invalid("Vui lòng nhập địa chỉ email hợp lệ.", EmailInput);
        if (!AuthValidation.IsPasswordLongEnough(PasswordInput.Password))
        {
            StatusText.Text = "Mật khẩu phải có ít nhất 8 ký tự.";
            PasswordInput.FocusInput();
            return false;
        }
        // So sánh nguyên văn để giữ nguyên cả chữ hoa, chữ thường và khoảng trắng trong mật khẩu.
        if (!AuthValidation.PasswordsMatch(PasswordInput.Password, ConfirmInput.Password))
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
