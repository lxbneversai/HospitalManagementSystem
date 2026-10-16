using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using HospitalManagementSystem.Models.Patient;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.Views.Patient;

public partial class PatientShell : UserControl
{
    public PatientService Service { get; }
    public PatientProfile Profile { get; private set; } = new();
    public event Action? SignedOut;
    private bool _busy;
    private bool _started;
    private string _route = "home";
    public PatientShell(PatientService? service = null) { Service = service ?? PatientService.Default; InitializeComponent(); }

    private async void View_Loaded(object sender, RoutedEventArgs e)
    {
        if (_started) return; _started = true;
        await NavigateAsync("home");
    }
    private async void Navigate_Click(object sender, RoutedEventArgs e) => await NavigateAsync((string)((Button)sender).Tag);
    private async void Reload_Click(object sender, RoutedEventArgs e) => await NavigateAsync(_route);

    public Task NavigateAsync(string route) => RunAsync(async () =>
    {
        SetProfile(await Service.GetProfileAsync());
        UserControl page;
        switch (route)
        {
            case "profile": page = new ProfilePage(this); break;
            case "booking":
                var booking = new BookingPage(this); await booking.LoadAsync(); page = booking; break;
            case "appointments":
                var appointments = new AppointmentsPage(this); await appointments.LoadAsync(); page = appointments; break;
            case "history":
                var history = new HistoryPage(this); await history.LoadAsync(); page = history; break;
            default: route = "home"; page = new HomePage(this); break;
        }
        _route = route;
        (PageTitle.Text, PageSubtitle.Text) = route switch
        {
            "profile" => ("Thông tin cá nhân", "Xem hồ sơ và cập nhật thông tin liên hệ của bạn"),
            "booking" => ("Đặt lịch khám", "Chọn bác sĩ và thời gian phù hợp để đặt khám"),
            "appointments" => ("Lịch khám của tôi", "Theo dõi và quản lý các lịch hẹn đã đặt"),
            "history" => ("Lịch sử khám bệnh", "Xem kết quả các lần khám đã được bác sĩ hoàn tất"),
            _ => ("Trang chủ", "Chăm sóc sức khỏe hôm nay để có cuộc sống tốt hơn")
        };
        PageHost.Content = page;
        PageTitle.Visibility = PageSubtitle.Visibility = route == "home" ? Visibility.Collapsed : Visibility.Visible;
        ReloadButton.Visibility = route == "home" ? Visibility.Collapsed : Visibility.Visible;
        PageScroller.ScrollToTop();
        foreach (Button button in NavigationPanel.Children)
        {
            var active = (string)button.Tag == route;
            button.Background = active ? new SolidColorBrush(Color.FromRgb(221,238,255)) : Brushes.Transparent;
            button.Foreground = active ? new SolidColorBrush(Color.FromRgb(0,123,255)) : new SolidColorBrush(Color.FromRgb(37,51,74));
            button.BorderBrush = active ? new SolidColorBrush(Color.FromRgb(0,123,255)) : Brushes.Transparent;
            button.FontWeight = FontWeights.Normal;
        }
    });

    public void SetProfile(PatientProfile profile) { Profile = profile; UserNameText.Text = profile.FullName; }
    public void Notify(string text, bool success = true)
    {
        StatusText.Text = text; StatusText.Foreground = (Brush)FindResource(success ? "SuccessBrush" : "ErrorBrush");
        StatusBar.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }
    public async Task RunAsync(Func<Task> action)
    {
        if (_busy) return;
        _busy = true; NavigationPanel.IsEnabled = PageHost.IsEnabled = SignOutButton.IsEnabled = ReloadButton.IsEnabled = false;
        Notify("Đang xử lý...");
        try { await action(); if (StatusText.Text == "Đang xử lý...") Notify(""); }
        catch (Exception ex) { Notify(PatientErrors.GetMessage(ex), false); }
        finally { _busy = false; NavigationPanel.IsEnabled = PageHost.IsEnabled = SignOutButton.IsEnabled = ReloadButton.IsEnabled = true; }
    }
    private async void SignOut_Click(object sender, RoutedEventArgs e) => await RunAsync(async () =>
    {
        await AuthenticationService.SignOutAsync(); SignedOut?.Invoke();
    });
}
