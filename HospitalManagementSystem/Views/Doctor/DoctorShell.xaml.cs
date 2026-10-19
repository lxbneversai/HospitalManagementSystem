using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Shapes;
using HospitalManagementSystem.Models.Doctor;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.Views.Doctor;

public partial class DoctorShell : UserControl
{
    public DoctorService Service { get; }
    public event Action? SignedOut;
    private DoctorProfile? _profile;
    private DoctorAppointment? _selectedAppointment;
    private DoctorPatient? _selectedPatient;
    private DoctorRecord? _selectedRecord;
    private string _scheduleDisplay = "Chưa cập nhật lịch làm việc";
    private string _route = "home";
    private Guid? _appointmentForRecord;
    private bool _busy;
    private bool _started;

    public DoctorShell(DoctorService? service = null) { Service = service ?? DoctorService.Default; InitializeComponent(); }
    private async void View_Loaded(object sender, RoutedEventArgs e) { if (_started) return; _started = true; await NavigateAsync("home"); }
    private async void Navigate_Click(object sender, RoutedEventArgs e) => await NavigateAsync(((Button)sender).Uid);
    private async void Reload_Click(object sender, RoutedEventArgs e) => await NavigateAsync(_route);
    private async void SignOut_Click(object sender, RoutedEventArgs e) { try { await AuthenticationService.SignOutAsync(); SignedOut?.Invoke(); } catch (Exception ex) { Notify(AuthenticationService.GetErrorMessage(ex), false); } }

    private async Task NavigateAsync(string route) => await RunAsync(async () =>
    {
        _profile = (await Service.GetProfileAsync()).SingleOrDefault() ?? throw new InvalidOperationException("Tài khoản chưa được liên kết hồ sơ bác sĩ.");
        if (route == "profile")
        {
            try
            {
                var schedule = await Service.GetScheduleAsync();
                _scheduleDisplay = schedule.Count == 0 ? "Chưa cập nhật lịch làm việc" : string.Join("\n", schedule.Select(s => s.Display));
            }
            catch
            {
                // Lịch làm việc là trường bổ sung; hồ sơ vẫn phải xem được nếu Supabase chưa có RPC này.
                _scheduleDisplay = "Chưa cập nhật lịch làm việc";
            }
        }
        UserNameText.Text = _profile.FullName;
        PageTitle.Text = route switch { "profile" => "Thông tin cá nhân", "appointments" => "Lịch khám", "appointment-detail" => "Chi tiết lịch khám", "patients" => "Quản lý bệnh nhân", "patient-detail" => "Chi tiết bệnh nhân", "create" => "Tạo hồ sơ bệnh án", "update" or "update-detail" => "Cập nhật hồ sơ bệnh án", "records" => "Tra cứu hồ sơ bệnh án", "record-detail" => "Chi tiết hồ sơ bệnh án", _ => "Trang chủ" };
        PageSubtitle.Text = route switch { "profile" => "Xem thông tin bác sĩ của bạn", "appointments" => "Danh sách lịch khám được phân công cho bác sĩ", "appointment-detail" => "Thông tin lịch hẹn và bệnh nhân", "patients" => "Tra cứu và cập nhật thông tin bệnh nhân", "patient-detail" => "Thông tin cá nhân và liên hệ bệnh nhân", "create" => "Tạo hồ sơ bệnh án cho bệnh nhân và lần khám tương ứng", "update" => "Tìm và chọn hồ sơ đã tạo để cập nhật thông tin", "update-detail" => "Xem và cập nhật thông tin hồ sơ bệnh án", "records" => "Tìm kiếm và xem hồ sơ bệnh án của bệnh nhân", "record-detail" => "Thông tin hồ sơ bệnh án của bệnh nhân", _ => "Chúc bác sĩ một ngày làm việc hiệu quả! Hãy chọn chức năng bên dưới để bắt đầu." };
        _route = route;
        PageHost.Content = route switch
        {
            "profile" => BuildProfile(),
            "appointments" => await BuildAppointmentsAsync(),
            "appointment-detail" => BuildAppointmentDetail(),
            "patients" => await BuildPatientsAsync(),
            "patient-detail" => BuildPatientDetail(),
            "create" => await BuildCreateRecordAsync(),
            "update" => await BuildUpdateRecordsAsync(),
            "update-detail" => BuildUpdateRecordDetail(),
            "records" => await BuildRecordSearchAsync(),
            "record-detail" => BuildRecordDetail(),
            _ => BuildHome()
        };
        foreach (Button button in NavigationPanel.Children)
        {
            bool active = button.Uid == (route == "appointment-detail" ? "appointments" : route == "patient-detail" ? "patients" : route == "update-detail" ? "update" : route == "record-detail" ? "records" : route);
            button.Background = active ? new SolidColorBrush(Color.FromRgb(225, 240, 255)) : Brushes.Transparent;
            button.Foreground = active ? new SolidColorBrush(Color.FromRgb(0, 112, 220)) : new SolidColorBrush(Color.FromRgb(37, 51, 74));
            button.BorderBrush = active ? new SolidColorBrush(Color.FromRgb(0, 112, 220)) : Brushes.Transparent;
            button.HorizontalContentAlignment = HorizontalAlignment.Left; button.Padding = new Thickness(14, 11, 8, 11); button.Margin = new Thickness(0, 3, 0, 3);
        }
    });

    private async Task RunAsync(Func<Task> action)
    {
        if (_busy) return; _busy = true; NavigationPanel.IsEnabled = false; Notify("Đang tải...");
        try { await action(); if (StatusText.Text == "Đang tải...") Notify(""); }
        catch (Exception ex) { Notify(DoctorService.GetMessage(ex), false); }
        finally { _busy = false; NavigationPanel.IsEnabled = true; }
    }

    private void Notify(string message, bool success = true)
    { StatusText.Text = message; StatusText.Foreground = success ? new SolidColorBrush(Color.FromRgb(35, 124, 83)) : new SolidColorBrush(Color.FromRgb(180, 55, 55)); StatusBar.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible; }

    private static Border Card() => new() { Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(219, 232, 247)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(24), Margin = new Thickness(0, 0, 0, 14) };
    private static TextBlock Section(string text) => new() { Text = text, FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(24, 53, 88)), Margin = new Thickness(0, 0, 0, 16) };
    private static void AddDetail(Panel panel, string label, string? value)
    { panel.Children.Add(new TextBlock { Text = label, Foreground = new SolidColorBrush(Color.FromRgb(91, 116, 147)), Margin = new Thickness(0, 7, 0, 3) }); panel.Children.Add(new TextBlock { Text = string.IsNullOrWhiteSpace(value) ? "—" : value, TextWrapping = TextWrapping.Wrap, FontSize = 15 }); }
    private TextBox Field(Panel panel, string label, string? value, bool multiline = false)
    {
        panel.Children.Add(new TextBlock { Text = label, Foreground = new SolidColorBrush(Color.FromRgb(70, 98, 133)), Margin = new Thickness(0, 8, 0, 5) });
        var box = new TextBox { Text = value ?? "", MinHeight = multiline ? 84 : 44, Padding = new Thickness(12, 10, 12, 10), AcceptsReturn = multiline, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap, VerticalScrollBarVisibility = multiline ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled, VerticalContentAlignment = multiline ? VerticalAlignment.Top : VerticalAlignment.Center, Style = (Style)FindResource("DoctorInput") };
        panel.Children.Add(box); return box;
    }
    private static void AddProfileField(Grid grid, string label, string? value, int row, int column)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 13) };
        panel.Children.Add(new TextBlock { Text = label, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(82, 111, 148)), Margin = new Thickness(0, 0, 0, 6) });
        panel.Children.Add(new Border { Background = new SolidColorBrush(Color.FromRgb(247, 250, 254)), BorderBrush = new SolidColorBrush(Color.FromRgb(216, 230, 246)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Padding = new Thickness(12, 12, 12, 12), Child = new TextBlock { Text = string.IsNullOrWhiteSpace(value) ? "—" : value, Foreground = new SolidColorBrush(Color.FromRgb(45, 69, 99)), TextTrimming = TextTrimming.CharacterEllipsis } });
        Grid.SetRow(panel, row); Grid.SetColumn(panel, column); grid.Children.Add(panel);
    }
    private DataGrid MakeGrid() => new()
    {
        AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false, SelectionMode = DataGridSelectionMode.Single,
        HeadersVisibility = DataGridHeadersVisibility.Column, MinHeight = 220, MaxHeight = 430, Margin = new Thickness(0, 0, 0, 8),
        GridLinesVisibility = DataGridGridLinesVisibility.Horizontal, HorizontalGridLinesBrush = new SolidColorBrush(Color.FromRgb(227, 236, 247)),
        ColumnHeaderStyle = (Style)FindResource("DoctorGridHeader"), CellStyle = (Style)FindResource("DoctorGridCell"),
        RowStyle = (Style)FindResource("DoctorGridRow"), BorderBrush = new SolidColorBrush(Color.FromRgb(220, 232, 246)), BorderThickness = new Thickness(1)
    };
    private static void AddColumn(DataGrid grid, string title, string path, double width) => grid.Columns.Add(new DataGridTextColumn { Header = title, Binding = new Binding(path), Width = width });
    private Button Button(string label, Action action, bool primary = false)
    {
        var b = new Button { Content = label, Padding = new Thickness(18, 10, 18, 10), Margin = new Thickness(0, 6, 8, 6), MinHeight = 40,
            Background = primary ? new SolidColorBrush(Color.FromRgb(21, 111, 224)) : Brushes.White,
            Foreground = primary ? Brushes.White : new SolidColorBrush(Color.FromRgb(21, 111, 224)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(21, 111, 224)), BorderThickness = new Thickness(1), Cursor = Cursors.Hand,
            Template = (ControlTemplate)FindResource("DoctorActionButton") };
        b.Click += (_, _) => action(); return b;
    }
    private TextBox Field(Panel panel, string label, string? value) => Field(panel, label, value, false);
    private static Window Dialog(string title, double width = 620) => new() { Title = title, Width = width, SizeToContent = SizeToContent.Height, MaxHeight = Math.Max(400, SystemParameters.WorkArea.Height - 50), WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = Application.Current.MainWindow, ResizeMode = ResizeMode.CanResize, Background = new SolidColorBrush(Color.FromRgb(246, 250, 255)), FontFamily = new FontFamily("Segoe UI"), FontSize = 14 };
}
