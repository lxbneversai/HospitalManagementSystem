using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using HospitalManagementSystem.Models.Receptionist;
using HospitalManagementSystem.Services;
using HospitalManagementSystem.Views.Shared;

namespace HospitalManagementSystem.Views.Receptionist;

public partial class ReceptionistShell : UserControl
{
    public ReceptionistService Service { get; }
    public ReceptionistProfile Profile { get; private set; } = new();
    public event Action? SignedOut;

    private bool _busy;
    private bool _started;
    private string _route = "home";

    public ReceptionistShell() : this(null)
    {
    }

    public ReceptionistShell(ReceptionistService? service)
    {
        Service = service ?? ReceptionistService.Default;
        InitializeComponent();
    }

    private async void View_Loaded(object sender, RoutedEventArgs e)
    {
        if (_started) return;
        _started = true;
        await NavigateAsync("home");
    }

    private async void Navigate_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string route })
            await NavigateAsync(route);
    }

    private async void Reload_Click(object sender, RoutedEventArgs e)
    {
        Func<Task>? load = PageHost.Content switch
        {
            PatientsPage patients => patients.LoadAsync,
            AppointmentSearchPage search => search.LoadAsync,
            ConfirmAppointmentsPage confirm => confirm.LoadAsync,
            CancelAppointmentsPage cancel => cancel.LoadAsync,
            _ => null
        };
        if (load is not null)
            await RunAsync(load);
        else
            await NavigateAsync(_route);
    }

    public Task NavigateAsync(string route) => RunAsync(async () =>
    {
        SetProfile(await Service.GetProfileAsync());

        UIElement page;
        HomePage? home = null;
        switch (route)
        {
            case "profile":
                page = PersonalProfileView.Build("Thông tin nhân viên lễ tân",
                [
                    ("Họ và tên", Profile.FullName), ("Mã nhân viên", Profile.EmployeeCode),
                    ("Số điện thoại", Profile.Phone), ("Email", Profile.Email),
                    ("Ca làm việc", Profile.WorkShift)
                ], Notify);
                break;
            case "patients":
                var patients = new PatientsPage(this);
                await patients.LoadAsync();
                page = patients;
                break;

            case "search":
                var search = new AppointmentSearchPage(this);
                await search.LoadAsync();
                page = search;
                break;

            case "confirm":
                var confirm = new ConfirmAppointmentsPage(this);
                await confirm.LoadAsync();
                page = confirm;
                break;

            case "cancel":
                var cancel = new CancelAppointmentsPage(this);
                await cancel.LoadAsync();
                page = cancel;
                break;

            default:
                route = "home";
                page = home = new HomePage(this);
                break;
        }

        _route = route;

        (PageTitle.Text, PageSubtitle.Text) = route switch
        {
            "profile" => ("Thông tin cá nhân", "Xem hồ sơ nhân viên và cập nhật mật khẩu đăng nhập"),
            "patients" => ("Quản lý bệnh nhân", "Tra cứu và quản lý thông tin bệnh nhân"),
            "search" => ("Tra cứu lịch khám", "Tìm lịch khám theo bác sĩ, bệnh nhân hoặc khoảng ngày"),
            "confirm" => ("Xác nhận lịch khám", "Danh sách lịch hẹn đang chờ xác nhận"),
            "cancel" => ("Hủy lịch khám", "Danh sách lịch khám có thể hủy"),
            _ => ("Trang chủ lễ tân", "Quản lý thông tin bệnh nhân và lịch khám")
        };

        PageHost.Content = page;
        ReloadButton.Visibility = Visibility.Visible;
        PageTitle.Visibility = PageSubtitle.Visibility = route == "home" ? Visibility.Collapsed : Visibility.Visible;
        Workspace.ScrollToTop();

        foreach (Button button in NavigationPanel.Children)
        {
            var active = (string)button.Tag == route;
            button.Background = active ? (Brush)FindResource("WorkspaceSelectionBrush") : Brushes.Transparent;
            button.Foreground = (Brush)FindResource(active ? "WorkspaceAccentBrush" : "WorkspaceNavTextBrush");
            button.BorderBrush = active ? (Brush)FindResource("WorkspaceAccentBrush") : Brushes.Transparent;
            button.FontWeight = FontWeights.Normal;
        }
        if (home is not null) home.ShowOverview(await Service.GetOverviewAsync());
    });

    public void SetProfile(ReceptionistProfile profile)
    {
        Profile = profile;
        UserNameText.Text = string.IsNullOrWhiteSpace(profile.FullName)
            ? "Nhân viên lễ tân"
            : profile.FullName;
    }

    public void Notify(string text, bool success = true)
    {
        StatusText.Text = text;
        StatusText.Foreground = (Brush)FindResource(success ? "SuccessBrush" : "ErrorBrush");
        StatusBar.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    public async Task RunAsync(Func<Task> action, bool showProgress = true)
    {
        if (_busy) return;
        _busy = true;
        NavigationPanel.IsEnabled = PageHost.IsEnabled = SignOutButton.IsEnabled = ReloadButton.IsEnabled = false;
        if (showProgress) Notify("Đang xử lý...");
        try
        {
            await action();
            if (showProgress && StatusText.Text == "Đang xử lý...") Notify("");
        }
        catch (Exception ex)
        {
            Notify(ReceptionistErrors.GetMessage(ex), false);
        }
        finally
        {
            _busy = false;
            NavigationPanel.IsEnabled = PageHost.IsEnabled = SignOutButton.IsEnabled = ReloadButton.IsEnabled = true;
        }
    }

    private async void SignOut_Click(object sender, RoutedEventArgs e) => await RunAsync(async () =>
    {
        await AuthenticationService.SignOutAsync();
        SignedOut?.Invoke();
    });
}
