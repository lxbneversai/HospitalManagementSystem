using System.Windows;
using System.Windows.Controls;
using HospitalManagementSystem.Services;
using HospitalManagementSystem.Views.Auth;
using HospitalManagementSystem.Views.Patient;
using HospitalManagementSystem.Views.Doctor;
using HospitalManagementSystem.Views.Receptionist;
using HospitalManagementSystem.Views.Admin;
using Supabase.Gotrue;

namespace HospitalManagementSystem;

/// <summary>
/// Điều phối các màn hình xác thực bằng cách thay nội dung của AuthHost.
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        ShowLogin();
    }

    // Nhận lại email và thông báo từ màn đăng ký để người dùng không phải nhập lại.
    private void ShowLogin(string email = "", string message = "")
    {
        var view = new LoginView();
        view.SetEmailAndMessage(email, message);
        // View phát sự kiện; MainWindow quyết định màn hình nào sẽ được hiển thị.
        view.RegistrationRequested += (_, _) => ShowRegistration();
        view.Authenticated += ShowAuthenticated;
        AuthHost.Content = view;
    }

    // Tạo biểu mẫu đăng ký mới; đăng ký thành công thì quay về đăng nhập, không tự vào hệ thống.
    private void ShowRegistration()
    {
        var view = new RegisterView();
        view.LoginRequested += ShowLogin;
        AuthHost.Content = view;
    }

    // Chỉ mở module theo vai trò thật sau khi kiểm tra trạng thái khóa.
    private async void ShowAuthenticated(User user)
    {
        AuthHost.Content = new TextBlock
        {
            Text = "Đang tải tài khoản...", FontSize = 22,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        try
        {
            var account = await UserAccountService.Default.GetCurrentAsync();
            var workspace = UserWorkspaceRouter.Resolve(account.Role, account.IsLocked);
            if (workspace == UserWorkspace.Locked)
            {
                await SupabaseService.Client.Auth.SignOut(Supabase.Gotrue.Constants.SignOutScope.Local);
                ShowLogin(user.Email ?? "", "Tài khoản của bạn đã bị khóa. Vui lòng liên hệ Quản trị viên để được hỗ trợ");
                return;
            }
            if (workspace == UserWorkspace.Patient)
            {
                var view = new PatientShell();
                view.SignedOut += () => ShowLogin();
                AuthHost.Content = view;
                return;
            }
            if (workspace == UserWorkspace.Doctor)
            {
                var view = new DoctorShell();
                view.SignedOut += () => ShowLogin();
                AuthHost.Content = view;
                return;
            }
            if (workspace == UserWorkspace.Receptionist)
            {
                var view = new ReceptionistShell();
                view.SignedOut += () => ShowLogin();
                AuthHost.Content = view;
                return;
            }
            if (workspace == UserWorkspace.Admin)
            {
                var view = new AdminShell();
                view.SignedOut += () => ShowLogin();
                AuthHost.Content = view;
                return;
            }
            ShowAccountSummary(user);
        }
        catch (Exception)
        {
            // Giữ màn tra cứu/lỗi cấu hình và nút đăng xuất nếu chưa đọc được account.
            ShowAccountSummary(user);
        }
    }

    // Các vai trò chưa có module riêng vẫn xem được trạng thái tài khoản.
    private void ShowAccountSummary(User user)
    {
        // Sau Auth, chỉ đọc role/trạng thái từ public.user_accounts bằng cùng access token.
        var panel = new StackPanel { MaxWidth = 500, Margin = new Thickness(32) };
        panel.Children.Add(new TextBlock
        {
            Text = "Đăng nhập thành công", Style = (Style)FindResource("FormTitle"),
            TextAlignment = TextAlignment.Center
        });
        panel.Children.Add(new TextBlock
        {
            Text = user.Email, Margin = new Thickness(0, 16, 0, 28),
            TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap
        });
        var signOut = new Button { Content = "Đăng xuất", Style = (Style)FindResource("PrimaryButton") };
        var error = new TextBlock
        {
            Foreground = (System.Windows.Media.Brush)FindResource("ErrorBrush"),
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 16, 0, 0)
        };
        var accountDetails = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 20),
            Foreground = (System.Windows.Media.Brush)FindResource("InkBrush")
        };
        var reload = new Button { Content = "Tải lại tài khoản", Margin = new Thickness(0, 0, 0, 12) };
        var loadingAccount = false;
        var signingOut = false;

        async Task LoadAccountAsync()
        {
            // Chặn yêu cầu tải trùng và không tải tài khoản trong lúc đang đăng xuất.
            if (loadingAccount || signingOut) return;
            loadingAccount = true;
            reload.IsEnabled = false;
            signOut.IsEnabled = false;
            error.Text = "";
            accountDetails.Text = "Đang tải tài khoản...";
            try
            {
                // Vai trò lấy từ database; không suy ra từ metadata hoặc tùy chọn của form.
                var account = await UserAccountService.Default.GetCurrentAsync();
                var roleName = account.Role switch
                {
                    "patient" => "Bệnh nhân", "doctor" => "Bác sĩ",
                    "receptionist" => "Lễ tân", "admin" => "Quản trị viên", _ => "Chưa xác định"
                };
                accountDetails.Text = $"Vai trò: {roleName}\nTrạng thái: "
                    + (account.IsLocked ? "Đã khóa" : "Đang hoạt động");
                if (account.IsLocked) error.Text = "Tài khoản đang bị khóa. Vui lòng liên hệ quản trị viên.";
            }
            catch (Exception ex)
            {
                accountDetails.Text = "Đã đăng nhập, nhưng chưa tải được tài khoản.";
                error.Text = DatabaseErrors.GetMessage(ex);
            }
            finally
            {
                loadingAccount = false;
                reload.IsEnabled = signOut.IsEnabled = true;
            }
        }

        reload.Click += async (_, _) => await LoadAccountAsync();
        signOut.Click += async (_, _) =>
        {
            // Khóa hai nút trong lúc chờ; nếu đăng xuất thất bại thì cho phép thử lại.
            signingOut = true;
            signOut.IsEnabled = false;
            reload.IsEnabled = false;
            error.Text = "";
            try { await AuthenticationService.SignOutAsync(); ShowLogin(); }
            catch (Exception ex)
            {
                error.Text = AuthenticationService.GetErrorMessage(ex);
                signingOut = false;
                reload.IsEnabled = signOut.IsEnabled = true;
            }
        };
        panel.Children.Add(accountDetails);
        panel.Children.Add(reload);
        panel.Children.Add(signOut);
        panel.Children.Add(error);
        var card = new Border
        {
            Style = (Style)FindResource("AuthCard"), HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, Child = panel
        };
        RoutedEventHandler? loaded = null;
        loaded = async (_, _) =>
        {
            // Bỏ đăng ký ngay để không gọi lại khi WPF phát Loaded nhiều lần cho cùng thẻ.
            card.Loaded -= loaded;
            await LoadAccountAsync();
        };
        card.Loaded += loaded;
        AuthHost.Content = card;
    }
}
