using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using HospitalManagementSystem.Services;
using Supabase.Gotrue;

namespace HospitalManagementSystem.Views.Auth;

/// <summary>
/// Đăng nhập và khôi phục mật khẩu qua ba bước: gửi email OTP, xác thực mã, đặt mật khẩu mới.
/// </summary>
public partial class LoginView : UserControl
{
    private enum FormStage { Login, RequestOtp, VerifyOtp, NewPassword }
    private FormStage _stage = FormStage.Login;
    private bool _busy;
    private readonly PasswordRecoveryService _recovery = new(
        new SupabasePasswordAuthApi(SupabaseService.CreateRecoveryApi()), PasswordRecoveryAccountService.Default.ExistsAsync);
    private readonly DispatcherTimer _cooldownTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private DateTimeOffset _nextSendAt = DateTimeOffset.MinValue;

    // MainWindow chỉ nhận Authenticated khi đăng nhập bằng mật khẩu, không nhận phiên OTP.
    public event EventHandler? RegistrationRequested;
    public event Action<User>? Authenticated;

    public LoginView()
    {
        InitializeComponent();
        _cooldownTimer.Tick += (_, _) => UpdateActions();
    }

    public void SetEmailAndMessage(string email, string message)
    {
        EmailInput.Text = email;
        ShowMessage(message, true);
    }

    private void View_Loaded(object sender, RoutedEventArgs e)
    {
        if (_nextSendAt > DateTimeOffset.UtcNow) _cooldownTimer.Start();
        FocusCurrentInput();
    }

    // Timer không giữ view cũ sống sau khi MainWindow điều hướng sang màn khác.
    private void View_Unloaded(object sender, RoutedEventArgs e) => _cooldownTimer.Stop();

    private async void Submit_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || !SubmitButton.IsEnabled) return;
        ShowMessage("");
        var email = EmailInput.Text.Trim();
        if (!Validate(email)) return;

        SetBusy(true);
        try
        {
            switch (_stage)
            {
                case FormStage.RequestOtp:
                    await SendOtpAsync(email);
                    break;
                case FormStage.VerifyOtp:
                    await _recovery.VerifyOtpAsync(OtpInput.Text.Trim());
                    SetStage(FormStage.NewPassword);
                    break;
                case FormStage.NewPassword:
                    await _recovery.SetNewPasswordAsync(PasswordInput.Password);
                    SetStage(FormStage.Login);
                    ShowMessage("Đổi mật khẩu thành công. Vui lòng đăng nhập bằng mật khẩu mới.", true);
                    break;
                default:
                    var user = await AuthenticationService.SignInAsync(email, PasswordInput.Password);
                    PasswordInput.Clear();
                    Authenticated?.Invoke(user);
                    break;
            }
        }
        catch (Exception ex) { ShowMessage(AuthenticationService.GetErrorMessage(ex)); }
        finally
        {
            SetBusy(false);
            FocusCurrentInput();
        }
    }

    // Kiểm tra trước khi gọi mạng; Supabase vẫn quyết định mã đúng/hết hạn và chính sách mật khẩu.
    private bool Validate(string email)
    {
        if (!AuthValidation.IsEmail(email))
        {
            ShowMessage("Vui lòng nhập địa chỉ email hợp lệ.");
            EmailInput.Focus();
            return false;
        }
        if (_stage == FormStage.VerifyOtp && !AuthValidation.IsRecoveryOtp(OtpInput.Text.Trim()))
        {
            ShowMessage("Vui lòng nhập mã OTP gồm 6 chữ số.");
            OtpInput.Focus();
            return false;
        }
        if (_stage == FormStage.Login && !AuthValidation.HasRequiredPassword(PasswordInput.Password))
        {
            ShowMessage("Vui lòng nhập mật khẩu.");
            PasswordInput.FocusInput();
            return false;
        }
        if (_stage == FormStage.NewPassword)
        {
            if (!AuthValidation.IsPasswordLongEnough(PasswordInput.Password))
            {
                ShowMessage("Mật khẩu phải có ít nhất 8 ký tự.");
                PasswordInput.FocusInput();
                return false;
            }
            if (!AuthValidation.PasswordsMatch(PasswordInput.Password, ConfirmPasswordInput.Password))
            {
                ShowMessage("Mật khẩu xác nhận không khớp.");
                ConfirmPasswordInput.FocusInput();
                return false;
            }
        }
        return true;
    }

    private async Task SendOtpAsync(string email)
    {
        await _recovery.SendOtpAsync(email);
        // Chỉ chuyển bước sau khi đã tìm thấy tài khoản trong DB và server nhận yêu cầu gửi OTP.
        EmailInput.Text = email;
        _nextSendAt = DateTimeOffset.UtcNow.AddSeconds(60);
        SetStage(FormStage.VerifyOtp);
        _cooldownTimer.Start();
    }

    private async void Resend_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _stage != FormStage.VerifyOtp || _nextSendAt > DateTimeOffset.UtcNow) return;
        SetBusy(true);
        ShowMessage("");
        try { await SendOtpAsync(EmailInput.Text.Trim()); }
        catch (Exception ex) { ShowMessage(AuthenticationService.GetErrorMessage(ex)); }
        finally { SetBusy(false); OtpInput.Focus(); }
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        EmailInput.IsEnabled = OtpInput.IsEnabled = PasswordInput.IsEnabled = ConfirmPasswordInput.IsEnabled = !busy;
        RegisterButton.IsEnabled = ForgotButton.IsEnabled = BackButton.IsEnabled = ChangeEmailButton.IsEnabled = !busy;
        UpdateActions();
    }

    private void UpdateActions()
    {
        // Khoảng chờ phía UI hạn chế bấm gửi liên tục; giới hạn thật vẫn do Supabase áp dụng.
        var seconds = (int)Math.Ceiling(Math.Max(0, (_nextSendAt - DateTimeOffset.UtcNow).TotalSeconds));
        ResendButton.Content = seconds > 0 ? $"Gửi lại mã ({seconds}s)" : "Gửi lại mã";
        ResendButton.IsEnabled = !_busy && seconds == 0;
        SubmitButton.IsEnabled = !_busy && (_stage != FormStage.RequestOtp || seconds == 0);
        SubmitButton.Content = _busy ? "Đang xử lý..." : _stage switch
        {
            FormStage.RequestOtp => seconds > 0 ? $"Gửi mã OTP ({seconds}s)" : "Gửi mã OTP",
            FormStage.VerifyOtp => "Xác thực OTP",
            FormStage.NewPassword => "Đặt lại mật khẩu",
            _ => "Đăng nhập"
        };
        if (seconds == 0) _cooldownTimer.Stop();
    }

    private void ShowMessage(string text, bool success = false)
    {
        StatusText.Text = text;
        StatusText.Foreground = (Brush)FindResource(success ? "SuccessBrush" : "ErrorBrush");
    }

    private void Register_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        PasswordInput.Clear();
        RegistrationRequested?.Invoke(this, EventArgs.Empty);
    }

    private void Forgot_Click(object sender, RoutedEventArgs e)
    {
        if (!_busy) { SetStage(FormStage.RequestOtp); FocusCurrentInput(); }
    }

    private async void Back_Click(object sender, RoutedEventArgs e) => await LeaveRecoveryAsync(FormStage.Login);
    private async void ChangeEmail_Click(object sender, RoutedEventArgs e) => await LeaveRecoveryAsync(FormStage.RequestOtp);

    private async Task LeaveRecoveryAsync(FormStage nextStage)
    {
        if (_busy) return;
        SetBusy(true);
        try
        {
            await _recovery.CancelAsync();
            SetStage(nextStage);
        }
        finally { SetBusy(false); FocusCurrentInput(); }
    }

    private void SetStage(FormStage stage)
    {
        _stage = stage;
        // Xóa OTP và cả bản hiện/ẩn của mật khẩu khi chuyển bước hoặc hủy khôi phục.
        OtpInput.Clear();
        PasswordInput.Clear();
        ConfirmPasswordInput.Clear();
        ShowMessage("");
        TitleText.Text = stage switch
        {
            FormStage.RequestOtp => "Quên mật khẩu",
            FormStage.VerifyOtp => "Xác thực OTP",
            FormStage.NewPassword => "Đặt mật khẩu mới",
            _ => "Đăng nhập"
        };
        SubtitleText.Text = stage switch
        {
            FormStage.RequestOtp => "Nhập email để nhận mã OTP đặt lại mật khẩu",
            FormStage.VerifyOtp => "Nhập mã OTP được gửi đến email của bạn",
            FormStage.NewPassword => "Nhập mật khẩu mới có ít nhất 8 ký tự",
            _ => "Vui lòng đăng nhập để tiếp tục"
        };
        EmailInput.IsReadOnly = stage is FormStage.VerifyOtp or FormStage.NewPassword;
        OtpPanel.Visibility = stage == FormStage.VerifyOtp ? Visibility.Visible : Visibility.Collapsed;
        PasswordPanel.Visibility = stage is FormStage.Login or FormStage.NewPassword ? Visibility.Visible : Visibility.Collapsed;
        ConfirmPasswordPanel.Visibility = stage == FormStage.NewPassword ? Visibility.Visible : Visibility.Collapsed;
        PasswordLabel.Text = stage == FormStage.NewPassword ? "Mật khẩu mới" : "Mật khẩu";
        PasswordInput.Placeholder = stage == FormStage.NewPassword ? "Nhập mật khẩu mới" : "Nhập mật khẩu";
        RegisterButton.Visibility = ForgotButton.Visibility = stage == FormStage.Login ? Visibility.Visible : Visibility.Collapsed;
        BackButton.Visibility = stage == FormStage.Login ? Visibility.Collapsed : Visibility.Visible;
        UpdateActions();
    }

    private void FocusCurrentInput()
    {
        if (_stage == FormStage.VerifyOtp) OtpInput.Focus();
        else if (_stage == FormStage.NewPassword || (_stage == FormStage.Login && EmailInput.Text.Length > 0)) PasswordInput.FocusInput();
        else EmailInput.Focus();
    }
}

