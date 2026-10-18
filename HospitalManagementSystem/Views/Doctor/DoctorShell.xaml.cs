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
        PageTitle.Text = route switch { "profile" => "Thông tin cá nhân", "appointments" => "Lịch khám", "appointment-detail" => "Chi tiết lịch khám", "patients" => "Quản lý bệnh nhân", "patient-detail" => "Chi tiết bệnh nhân", "create" => "Tạo hồ sơ bệnh án", "update" => "Cập nhật hồ sơ bệnh án", "records" => "Tra cứu hồ sơ bệnh án", _ => "Trang chủ" };
        PageSubtitle.Text = route switch { "profile" => "Xem thông tin bác sĩ của bạn", "appointments" => "Danh sách lịch khám được phân công cho bác sĩ", "appointment-detail" => "Thông tin lịch hẹn và bệnh nhân", "patients" => "Tra cứu và cập nhật thông tin bệnh nhân", "patient-detail" => "Thông tin cá nhân và liên hệ bệnh nhân", "create" => "Tạo hồ sơ bệnh án cho bệnh nhân và lần khám tương ứng", "update" => "Tìm và chọn hồ sơ đã tạo để cập nhật thông tin", "records" => "Tìm kiếm và xem hồ sơ bệnh án của bệnh nhân", _ => "Chúc bác sĩ một ngày làm việc hiệu quả! Hãy chọn chức năng bên dưới để bắt đầu." };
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
            "records" => await BuildRecordSearchAsync(),
            _ => BuildHome()
        };
        foreach (Button button in NavigationPanel.Children)
        {
            bool active = button.Uid == (route == "appointment-detail" ? "appointments" : route == "patient-detail" ? "patients" : route);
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

    private UIElement BuildHome()
    {
        var root = new StackPanel();
        var welcome = Card(); welcome.Background = new SolidColorBrush(Color.FromRgb(228, 242, 255));
        welcome.Padding = new Thickness(20, 10, 16, 10); welcome.Margin = new Thickness(0, 0, 0, 2);
        var hero = new Grid { MinHeight = 96 }; hero.ColumnDefinitions.Add(new ColumnDefinition()); hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
        var heroText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        heroText.Children.Add(new TextBlock { Text = $"Chào mừng, BS. {_profile!.FullName}!", FontSize = 22, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(20, 54, 92)), TextWrapping = TextWrapping.Wrap });
        heroText.Children.Add(new TextBlock { Text = "Chúc bác sĩ một ngày làm việc hiệu quả!", FontSize = 14, Foreground = new SolidColorBrush(Color.FromRgb(82, 113, 149)), Margin = new Thickness(0, 4, 0, 0) });
        heroText.Children.Add(new TextBlock { Text = "Hãy chọn chức năng bên dưới để bắt đầu.", FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(103, 130, 162)), Margin = new Thickness(0, 2, 0, 0) });
        hero.Children.Add(heroText);
        var hospital = BuildHospitalIllustration();
        Grid.SetColumn(hospital, 1); hero.Children.Add(hospital); welcome.Child = hero;
        root.Children.Add(welcome);
        var grid = new UniformGrid { Columns = 4, Margin = new Thickness(-6, 4, -6, 0) };
        var cards = new[]
        {
            ("appointments", "Lịch khám được phân công", "Xem danh sách lịch khám của bác sĩ", "▣", Color.FromRgb(225, 239, 255), Color.FromRgb(24, 119, 230)),
            ("patients", "Quản lý thông tin bệnh nhân", "Xem và cập nhật thông tin bệnh nhân", "♧", Color.FromRgb(225, 248, 237), Color.FromRgb(24, 173, 112)),
            ("create", "Tạo hồ sơ bệnh án", "Tạo mới hồ sơ bệnh án sau khi khám", "✚", Color.FromRgb(242, 231, 255), Color.FromRgb(137, 65, 220)),
            ("update", "Cập nhật hồ sơ bệnh án", "Cập nhật thông tin hồ sơ bệnh án", "▱", Color.FromRgb(255, 240, 222), Color.FromRgb(237, 144, 28)),
            ("records", "Tra cứu hồ sơ bệnh án", "Tìm kiếm và xem lịch sử khám chữa bệnh", "⌕", Color.FromRgb(255, 231, 232), Color.FromRgb(218, 61, 71))
        };
        foreach (var (route, title, desc, icon, iconBackground, iconForeground) in cards)
        {
            var cardContent = new StackPanel();
            cardContent.Children.Add(new Border { Background = new SolidColorBrush(iconBackground), CornerRadius = new CornerRadius(10), Width = 42, Height = 42, HorizontalAlignment = HorizontalAlignment.Left, Child = BuildCardIcon(route, new SolidColorBrush(iconForeground)) });
            cardContent.Children.Add(new TextBlock { Text = title, FontSize = 11.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0), Foreground = new SolidColorBrush(Color.FromRgb(24, 53, 88)) });
            cardContent.Children.Add(new TextBlock { Text = desc, Foreground = new SolidColorBrush(Color.FromRgb(102, 126, 156)), Margin = new Thickness(0, 4, 14, 0), TextWrapping = TextWrapping.Wrap, FontSize = 10.5 });
            var button = new Button { Content = cardContent, Tag = route, Margin = new Thickness(6), Padding = new Thickness(11), Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(216, 231, 248)), BorderThickness = new Thickness(1), HorizontalContentAlignment = HorizontalAlignment.Left, VerticalContentAlignment = VerticalAlignment.Top, MinHeight = 116, Cursor = Cursors.Hand };
            button.Click += async (_, _) => await NavigateAsync(route); grid.Children.Add(button);
        }
        root.Children.Add(grid); return root;
    }

    private static UIElement BuildCardIcon(string route, Brush brush)
    {
        var data = route switch
        {
            "appointments" => "M5,5 L19,5 L19,20 L5,20 Z M8,3 L8,7 M16,3 L16,7 M5,9 L19,9 M8,12 L10,12 M13,12 L16,12 M8,15 L10,15",
            "patients" => "M10,11 A3,3 0 1 0 10,5 A3,3 0 1 0 10,11 M17,12 A2.5,2.5 0 1 0 17,7 M3,20 C3,15 6,13 10,13 C14,13 17,15 17,20 Z M15,14 C18,14 21,16 21,20",
            "create" => "M6,3 L15,3 L19,7 L19,21 L6,21 Z M15,3 L15,7 L19,7 M9,13 L16,13 M12.5,9.5 L12.5,16.5",
            "update" => "M3,7 L10,7 L12,9 L21,9 L21,19 L3,19 Z M3,7 L3,5 L10,5 L12,7",
            _ => "M5,3 L15,3 L19,7 L19,16 M15,3 L15,7 L19,7 M8,11 L15,11 M8,14 L13,14 M8,17 L11,17 M15,17 L21,23 M17,15 A4,4 0 1 0 17,23 A4,4 0 1 0 17,15"
        };
        return new Viewbox { Width = 24, Height = 24, Stretch = Stretch.Uniform, Child = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(data), Stroke = brush, StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Fill = Brushes.Transparent
        } };
    }

    private static UIElement BuildHospitalIllustration()
    {
        var art = new Canvas { Width = 220, Height = 104, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, ClipToBounds = true };
        var sky = new SolidColorBrush(Color.FromRgb(224, 241, 255));
        void Rect(double x, double y, double width, double height, Brush fill, double radius = 0)
        {
            var shape = new Rectangle { Width = width, Height = height, Fill = fill, RadiusX = radius, RadiusY = radius };
            Canvas.SetLeft(shape, x); Canvas.SetTop(shape, y); art.Children.Add(shape);
        }
        void Circle(double x, double y, double size, Brush fill)
        {
            var shape = new Ellipse { Width = size, Height = size, Fill = fill };
            Canvas.SetLeft(shape, x); Canvas.SetTop(shape, y); art.Children.Add(shape);
        }
        Circle(10, 8, 22, Brushes.White); Circle(23, 3, 28, Brushes.White); Circle(40, 10, 20, Brushes.White);
        Circle(167, 13, 20, Brushes.White); Circle(180, 6, 27, Brushes.White); Circle(197, 14, 18, Brushes.White);
        var green = new SolidColorBrush(Color.FromRgb(115, 208, 177));
        Circle(2, 61, 35, green); Circle(18, 53, 30, green); Circle(191, 59, 36, green); Circle(174, 52, 30, green);
        Rect(34, 37, 151, 67, new SolidColorBrush(Color.FromRgb(174, 218, 246)), 3);
        Rect(61, 25, 96, 79, Brushes.White, 3);
        Rect(75, 34, 68, 70, new SolidColorBrush(Color.FromRgb(226, 244, 255)));
        Rect(91, 18, 27, 86, new SolidColorBrush(Color.FromRgb(91, 176, 229)), 2);
        Rect(84, 21, 42, 7, new SolidColorBrush(Color.FromRgb(91, 176, 229)), 2);
        Rect(97, 33, 15, 26, Brushes.White, 2);
        Rect(101, 37, 7, 18, new SolidColorBrush(Color.FromRgb(239, 70, 82)));
        Rect(96, 42, 17, 7, new SolidColorBrush(Color.FromRgb(239, 70, 82)));
        for (var i = 0; i < 3; i++)
        {
            Rect(79 + i * 19, 65, 9, 9, new SolidColorBrush(Color.FromRgb(123, 192, 232)), 1);
            Rect(79 + i * 19, 82, 9, 9, new SolidColorBrush(Color.FromRgb(123, 192, 232)), 1);
        }
        Rect(0, 98, 220, 6, new SolidColorBrush(Color.FromRgb(146, 214, 186)));
        return art;
    }

    private UIElement BuildProfile()
    {
        var card = Card(); var body = new StackPanel(); card.Child = body;
        body.Children.Add(Section("Thông tin bác sĩ"));
        var identity = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
        identity.Children.Add(new Border { Width = 52, Height = 52, CornerRadius = new CornerRadius(26), Background = new SolidColorBrush(Color.FromRgb(229, 240, 252)), Child = new TextBlock { Text = "♙", FontSize = 30, Foreground = new SolidColorBrush(Color.FromRgb(123, 151, 183)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
        var name = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
        name.Children.Add(new TextBlock { Text = _profile!.FullName, FontSize = 17, FontWeight = FontWeights.SemiBold }); name.Children.Add(new TextBlock { Text = "Bác sĩ", Foreground = new SolidColorBrush(Color.FromRgb(103, 130, 162)), Margin = new Thickness(0, 3, 0, 0) }); identity.Children.Add(name); body.Children.Add(identity);
        var fields = new Grid(); fields.ColumnDefinitions.Add(new ColumnDefinition()); fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) }); fields.ColumnDefinitions.Add(new ColumnDefinition());
        for (var i = 0; i < 3; i++) fields.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        AddProfileField(fields, "Họ và tên", _profile.FullName, 0, 0); AddProfileField(fields, "Mã bác sĩ", _profile.DoctorCode, 0, 2);
        AddProfileField(fields, "Chuyên khoa", _profile.Specialty, 1, 0); AddProfileField(fields, "Số điện thoại", _profile.Phone, 1, 2);
        AddProfileField(fields, "Email", _profile.Email, 2, 0); AddProfileField(fields, "Lịch làm việc", _scheduleDisplay, 2, 2);
        body.Children.Add(fields);
        body.Children.Add(new Border { BorderBrush = new SolidColorBrush(Color.FromRgb(222, 234, 247)), BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(0, 18, 0, 0), Padding = new Thickness(0, 14, 0, 0), Child = new TextBlock { Text = "Thông tin bác sĩ được quản lý bởi quản trị viên.", Foreground = new SolidColorBrush(Color.FromRgb(103, 130, 162)), FontSize = 13 } });
        body.Children.Add(Button("Đổi mật khẩu", ChangePassword, true));
        return card;
    }

    private void ChangePassword()
    {
        var window = Dialog("Đổi mật khẩu", 520);
        var body = new StackPanel { Margin = new Thickness(26) }; window.Content = body;
        var current = PasswordField(body, "Mật khẩu hiện tại");
        var next = PasswordField(body, "Mật khẩu mới");
        var confirm = PasswordField(body, "Xác nhận mật khẩu mới");
        body.Children.Add(new TextBlock { Text = "Mật khẩu mới cần có ít nhất 8 ký tự.", Foreground = new SolidColorBrush(Color.FromRgb(103, 130, 162)), Margin = new Thickness(0, 2, 0, 12) });
        body.Children.Add(Button("Lưu mật khẩu mới", async () =>
        {
            try { await Service.ChangePasswordAsync(current.Password, next.Password, confirm.Password); window.Close(); Notify("Đã đổi mật khẩu thành công."); }
            catch (Exception ex) { Notify(DoctorService.GetMessage(ex), false); }
        }, true));
        window.ShowDialog();
    }

    private static PasswordBox PasswordField(Panel panel, string label)
    {
        panel.Children.Add(new TextBlock { Text = label, Foreground = new SolidColorBrush(Color.FromRgb(70, 98, 133)), Margin = new Thickness(0, 8, 0, 5) });
        var box = new PasswordBox { MinHeight = 44, Padding = new Thickness(12, 10, 12, 10), FontSize = 14, BorderBrush = new SolidColorBrush(Color.FromRgb(213, 227, 242)), BorderThickness = new Thickness(1) };
        panel.Children.Add(box); return box;
    }

    private async Task<UIElement> BuildAppointmentsAsync()
    {
        var today = DateTime.Today;
        var weekStart = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var weekEnd = weekStart.AddDays(6);
        var currentRows = await Service.GetAppointmentsAsync("", weekStart, weekEnd);
        var root = new StackPanel(); var card = Card();
        card.CornerRadius = new CornerRadius(8); card.BorderBrush = new SolidColorBrush(Color.FromRgb(222, 233, 246)); card.Padding = new Thickness(16);
        root.Children.Add(card);
        var body = new StackPanel(); card.Child = body;
        var sectionTitle = Section("Danh sách lịch khám"); sectionTitle.Margin = new Thickness(0, 0, 0, 12); body.Children.Add(sectionTitle);
        var search = new TextBox { Tag = "Tìm mã lịch hẹn hoặc tên bệnh nhân", Margin = new Thickness(0, 0, 8, 10), Style = (Style)FindResource("DoctorInput") };
        var status = new ComboBox { ItemsSource = new[] { "Tất cả trạng thái", "Chờ xác nhận", "Đã xác nhận", "Đã khám", "Đã hủy", "Từ chối" }, SelectedIndex = 0, Margin = new Thickness(0, 0, 8, 10), Style = (Style)FindResource("DoctorSelect") };
        var period = new ComboBox { ItemsSource = new[] { "Tuần hiện tại", "Tất cả lịch" }, SelectedIndex = 0, Margin = new Thickness(0, 0, 0, 10), Style = (Style)FindResource("DoctorSelect") };
        var table = MakeGrid(); AddColumn(table, "Mã lịch hẹn", "Code", 105); AddColumn(table, "Bệnh nhân", "PatientName", 150); AddColumn(table, "Ngày khám", "DateLabel", 95); AddColumn(table, "Giờ khám", "TimeLabel", 75); AddColumn(table, "Trạng thái", "StatusLabel", 115);
        table.Columns.Add(new DataGridTemplateColumn { Header = "Thao tác", Width = 120, CellTemplate = (DataTemplate)FindResource("DoctorAppointmentActionTemplate") });
        var columnWeights = new[] { 1.15, 1.45, 1.1, 1.15, 1.2, 1.1 };
        for (var i = 0; i < table.Columns.Count; i++)
            table.Columns[i].Width = new DataGridLength(columnWeights[i], DataGridLengthUnitType.Star);
        table.MinHeight = 168; table.MaxHeight = 420; table.Margin = new Thickness(0);
        table.BorderBrush = Brushes.Transparent; table.BorderThickness = new Thickness(0);
        table.ColumnHeaderStyle = new Style(typeof(DataGridColumnHeader))
        {
            Setters =
            {
                new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(239, 245, 252))),
                new Setter(Control.ForegroundProperty, new SolidColorBrush(Color.FromRgb(82, 107, 139))),
                new Setter(Control.FontWeightProperty, FontWeights.SemiBold),
                new Setter(Control.PaddingProperty, new Thickness(9, 9, 7, 9)),
                new Setter(Control.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(225, 234, 245))),
                new Setter(Control.BorderThicknessProperty, new Thickness(0, 0, 0, 1))
            }
        };
        table.RowStyle = new Style(typeof(DataGridRow))
        {
            Setters = { new Setter(FrameworkElement.MinHeightProperty, 38.0), new Setter(Control.BackgroundProperty, Brushes.White) },
            Triggers = { new Trigger { Property = DataGridRow.IsMouseOverProperty, Value = true, Setters = { new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(247, 250, 255))) } } }
        };
        table.CellStyle = new Style(typeof(DataGridCell))
        {
            Setters = { new Setter(Control.PaddingProperty, new Thickness(9, 7, 7, 7)), new Setter(Control.BorderThicknessProperty, new Thickness(0)), new Setter(Control.ForegroundProperty, new SolidColorBrush(Color.FromRgb(48, 73, 103))) }
        };
        var toolbar = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch };
        toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.8, GridUnitType.Star) });
        toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.9, GridUnitType.Star) });
        Grid.SetColumn(search, 0); Grid.SetColumn(status, 1); Grid.SetColumn(period, 2);
        toolbar.Children.Add(search); toolbar.Children.Add(status); toolbar.Children.Add(period);
        body.Children.Add(toolbar);
        var tableFrame = new Border { BorderBrush = new SolidColorBrush(Color.FromRgb(221, 232, 246)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Background = Brushes.White, Child = table, ClipToBounds = true };
        body.Children.Add(tableFrame);
        var emptyNotice = new TextBlock { Text = "Chưa có lịch khám trong khoảng thời gian này.", Foreground = new SolidColorBrush(Color.FromRgb(111, 134, 160)), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) };
        body.Children.Add(emptyNotice);
        UpdateAppointments(currentRows);
        var searchTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        searchTimer.Tick += async (_, _) => { searchTimer.Stop(); await RunAsync(LoadAppointments); };
        search.TextChanged += (_, _) => { searchTimer.Stop(); searchTimer.Start(); };
        period.SelectionChanged += async (_, _) => await RunAsync(LoadAppointments);
        status.SelectionChanged += (_, _) => UpdateAppointments(currentRows);
        async Task LoadAppointments()
        {
            var useWeek = period.SelectedIndex == 0;
            currentRows = await Service.GetAppointmentsAsync(search.Text, useWeek ? weekStart : null, useWeek ? weekEnd : null);
            UpdateAppointments(currentRows);
        }
        void UpdateAppointments(List<DoctorAppointment> data)
        {
            var selected = status.SelectedItem?.ToString() ?? "Tất cả trạng thái";
            var filtered = data.Where(a => selected == "Tất cả trạng thái" || a.StatusLabel == selected).ToList();
            table.ItemsSource = filtered;
            emptyNotice.Visibility = filtered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        return root;
    }

    private void AppointmentDetails_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is DoctorAppointment appointment)
        {
            _selectedAppointment = appointment;
            _ = NavigateAsync("appointment-detail");
        }
    }

    private UIElement BuildAppointmentDetail()
    {
        if (_selectedAppointment is not DoctorAppointment appointment)
            return new TextBlock { Text = "Không tìm thấy lịch hẹn. Hãy quay lại danh sách lịch khám.", Foreground = new SolidColorBrush(Color.FromRgb(111, 134, 160)) };

        var card = Card(); card.CornerRadius = new CornerRadius(8); card.BorderBrush = new SolidColorBrush(Color.FromRgb(222, 233, 246));
        var body = new StackPanel(); card.Child = body;
        var sectionTitle = Section("Thông tin lịch khám"); sectionTitle.Margin = new Thickness(0, 0, 0, 12); body.Children.Add(sectionTitle);
        var fields = new Grid();
        fields.ColumnDefinitions.Add(new ColumnDefinition()); fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) }); fields.ColumnDefinitions.Add(new ColumnDefinition());
        for (var i = 0; i < 4; i++) fields.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        AddProfileField(fields, "Mã lịch hẹn", appointment.Code, 0, 0);
        AddProfileField(fields, "Trạng thái", appointment.StatusLabel, 0, 2);
        AddProfileField(fields, "Họ và tên bệnh nhân", appointment.PatientName, 1, 0);
        AddProfileField(fields, "Mã bệnh nhân", appointment.PatientCode, 1, 2);
        AddProfileField(fields, "Ngày khám", appointment.DateLabel, 2, 0);
        AddProfileField(fields, "Giờ khám", appointment.TimeLabel, 2, 2);
        var reason = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        reason.Children.Add(new TextBlock { Text = "Lý do khám / Triệu chứng sơ bộ", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(82, 111, 148)), Margin = new Thickness(0, 0, 0, 6) });
        reason.Children.Add(new Border { Background = new SolidColorBrush(Color.FromRgb(247, 250, 254)), BorderBrush = new SolidColorBrush(Color.FromRgb(216, 230, 246)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), MinHeight = 74, Padding = new Thickness(12), Child = new TextBlock { Text = string.IsNullOrWhiteSpace(appointment.Reason) ? "—" : appointment.Reason, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.FromRgb(45, 69, 99)) } });
        Grid.SetRow(reason, 3); Grid.SetColumn(reason, 0); Grid.SetColumnSpan(reason, 3); fields.Children.Add(reason);
        body.Children.Add(fields);
        body.Children.Add(new Border { BorderBrush = new SolidColorBrush(Color.FromRgb(222, 234, 247)), BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(0, 2, 0, 8), Padding = new Thickness(0, 12, 0, 0), Child = new TextBlock { Text = "Bác sĩ có thể tạo hồ sơ bệnh án sau khi lịch khám đủ điều kiện.", Foreground = new SolidColorBrush(Color.FromRgb(103, 130, 162)), FontSize = 12 } });
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        actions.Children.Add(Button("Quay lại", async () => await NavigateAsync("appointments")));
        actions.Children.Add(Button("Tạo hồ sơ bệnh án", async () => { _appointmentForRecord = appointment.Id; await NavigateAsync("create"); }, true));
        body.Children.Add(actions);
        return card;
    }

    private async Task<UIElement> BuildPatientsAsync()
    {
        var root = new StackPanel(); var card = Card(); card.CornerRadius = new CornerRadius(8); card.Padding = new Thickness(16); root.Children.Add(card);
        var body = new StackPanel(); card.Child = body;
        var heading = Section("Danh sách bệnh nhân"); heading.Margin = new Thickness(0, 0, 0, 12); body.Children.Add(heading);
        var search = new TextBox { Tag = "Tìm tên, số điện thoại hoặc mã bệnh nhân", Margin = new Thickness(0, 0, 0, 10), Style = (Style)FindResource("DoctorInput") };
        var grid = MakeGrid(); AddColumn(grid, "Mã bệnh nhân", "PatientCode", 130); AddColumn(grid, "Họ và tên", "FullName", 220); AddColumn(grid, "Ngày sinh", "BirthLabel", 120); AddColumn(grid, "Giới tính", "Gender", 100); AddColumn(grid, "Số điện thoại", "Phone", 150);
        grid.Columns.Add(new DataGridTemplateColumn { Header = "Thao tác", Width = 130, CellTemplate = (DataTemplate)FindResource("DoctorPatientActionTemplate") });
        var weights = new[] { 1.1, 1.6, 1.0, 0.8, 1.2, 1.1 };
        for (var i = 0; i < grid.Columns.Count; i++) grid.Columns[i].Width = new DataGridLength(weights[i], DataGridLengthUnitType.Star);
        grid.MinHeight = 168; grid.MaxHeight = 430; grid.BorderBrush = Brushes.Transparent; grid.BorderThickness = new Thickness(0); grid.Margin = new Thickness(0);
        var border = new SolidColorBrush(Color.FromRgb(225, 234, 245));
        grid.ColumnHeaderStyle = new Style(typeof(DataGridColumnHeader))
        {
            Setters = { new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(239, 245, 252))), new Setter(Control.ForegroundProperty, new SolidColorBrush(Color.FromRgb(82, 107, 139))), new Setter(Control.FontWeightProperty, FontWeights.SemiBold), new Setter(Control.PaddingProperty, new Thickness(9, 9, 7, 9)), new Setter(Control.BorderBrushProperty, border), new Setter(Control.BorderThicknessProperty, new Thickness(0, 0, 0, 1)) }
        };
        grid.RowStyle = new Style(typeof(DataGridRow)) { Setters = { new Setter(FrameworkElement.MinHeightProperty, 38.0), new Setter(Control.BackgroundProperty, Brushes.White) }, Triggers = { new Trigger { Property = DataGridRow.IsMouseOverProperty, Value = true, Setters = { new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(247, 250, 255))) } } } };
        grid.CellStyle = new Style(typeof(DataGridCell)) { Setters = { new Setter(Control.PaddingProperty, new Thickness(9, 7, 7, 7)), new Setter(Control.BorderThicknessProperty, new Thickness(0)), new Setter(Control.ForegroundProperty, new SolidColorBrush(Color.FromRgb(48, 73, 103))) } };
        var toolbar = new Grid(); toolbar.ColumnDefinitions.Add(new ColumnDefinition()); Grid.SetColumn(search, 0); toolbar.Children.Add(search); body.Children.Add(toolbar);
        var frame = new Border { BorderBrush = border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Background = Brushes.White, Child = grid, ClipToBounds = true };
        body.Children.Add(frame);
        var empty = new TextBlock { Text = "Chưa có bệnh nhân trong phạm vi lịch khám được phân công.", Foreground = new SolidColorBrush(Color.FromRgb(111, 134, 160)), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) };
        body.Children.Add(empty);
        var patients = await Service.GetPatientsAsync();
        void ApplyFilter()
        {
            var text = search.Text.Trim();
            var filtered = string.IsNullOrEmpty(text) ? patients : patients.Where(p =>
                (p.PatientCode?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false)
                || p.FullName.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                || p.Phone.Contains(text, StringComparison.OrdinalIgnoreCase)).ToList();
            grid.ItemsSource = filtered;
            empty.Visibility = filtered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        ApplyFilter();
        var searchTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        searchTimer.Tick += (_, _) => { searchTimer.Stop(); ApplyFilter(); };
        search.TextChanged += (_, _) => { searchTimer.Stop(); searchTimer.Start(); };
        body.Children.Add(new TextBlock { Text = "Thông tin chỉ hiển thị trong phạm vi bệnh nhân có lịch khám được phân công cho bác sĩ.", Foreground = Brushes.SlateGray, Margin = new Thickness(0, 10, 0, 0), TextWrapping = TextWrapping.Wrap, FontSize = 12 });
        return root;
    }

    private void PatientDetails_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is DoctorPatient patient)
        {
            _selectedPatient = patient;
            _ = NavigateAsync("patient-detail");
        }
    }

    private UIElement BuildPatientDetail()
    {
        if (_selectedPatient is not DoctorPatient patient)
            return new TextBlock { Text = "Không tìm thấy bệnh nhân. Hãy quay lại danh sách.", Foreground = new SolidColorBrush(Color.FromRgb(111, 134, 160)) };
        var card = Card(); card.CornerRadius = new CornerRadius(8); card.BorderBrush = new SolidColorBrush(Color.FromRgb(222, 233, 246));
        var body = new StackPanel(); card.Child = body;
        var title = Section("Thông tin bệnh nhân"); title.Margin = new Thickness(0, 0, 0, 12); body.Children.Add(title);
        var fields = new Grid(); fields.ColumnDefinitions.Add(new ColumnDefinition()); fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) }); fields.ColumnDefinitions.Add(new ColumnDefinition());
        for (var i = 0; i < 3; i++) fields.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        AddProfileField(fields, "Họ và tên", patient.FullName, 0, 0); AddProfileField(fields, "Mã bệnh nhân", patient.PatientCode, 0, 2);
        AddProfileField(fields, "Ngày sinh", patient.BirthLabel, 1, 0); AddProfileField(fields, "Giới tính", patient.Gender, 1, 2);
        AddProfileField(fields, "Tiền sử bệnh", patient.MedicalHistory, 2, 0);
        body.Children.Add(fields);
        body.Children.Add(Section("Thông tin liên hệ"));
        var contact = new Grid(); contact.ColumnDefinitions.Add(new ColumnDefinition()); contact.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) }); contact.ColumnDefinitions.Add(new ColumnDefinition());
        contact.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); contact.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var phone = AddEditableProfileField(contact, "Số điện thoại", patient.Phone, 0, 0);
        var email = AddEditableProfileField(contact, "Email", patient.Email, 0, 2);
        var address = AddEditableProfileField(contact, "Địa chỉ", patient.Address, 1, 0, true);
        Grid.SetColumnSpan(address.Parent as UIElement, 3);
        body.Children.Add(contact);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        actions.Children.Add(Button("Quay lại", async () => await NavigateAsync("patients")));
        actions.Children.Add(Button("Lưu thông tin", async () =>
        {
            try { await Service.UpdatePatientAsync(patient.Id, phone.Text, email.Text, address.Text); await NavigateAsync("patients"); Notify("Đã cập nhật thông tin bệnh nhân."); }
            catch (Exception ex) { Notify(DoctorService.GetMessage(ex), false); }
        }, true));
        body.Children.Add(actions);
        return card;
    }

    private TextBox AddEditableProfileField(Grid grid, string label, string? value, int row, int column, bool multiline = false)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 13) };
        panel.Children.Add(new TextBlock { Text = label, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(82, 111, 148)), Margin = new Thickness(0, 0, 0, 6) });
        var box = new TextBox { Text = value ?? "", MinHeight = multiline ? 76 : 44, Padding = new Thickness(12, 10, 12, 10), AcceptsReturn = multiline, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap, VerticalContentAlignment = multiline ? VerticalAlignment.Top : VerticalAlignment.Center, Style = (Style)FindResource("DoctorInput") };
        panel.Children.Add(box); Grid.SetRow(panel, row); Grid.SetColumn(panel, column); grid.Children.Add(panel); return box;
    }

    private async Task<UIElement> BuildCreateRecordAsync()
    {
        var root = new StackPanel(); var card = Card(); card.CornerRadius = new CornerRadius(8); card.Padding = new Thickness(18); root.Children.Add(card);
        var body = new StackPanel(); card.Child = body;
        var selectionTitle = Section("Thông tin bệnh nhân và lần khám"); selectionTitle.Margin = new Thickness(0, 0, 0, 12); body.Children.Add(selectionTitle);
        var selectors = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        selectors.ColumnDefinitions.Add(new ColumnDefinition()); selectors.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); selectors.ColumnDefinitions.Add(new ColumnDefinition());
        var searchPanel = new StackPanel(); var candidatePanel = new StackPanel();
        searchPanel.Children.Add(new TextBlock { Text = "Tìm lịch khám", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(82, 111, 148)), Margin = new Thickness(0, 0, 0, 6) });
        var filter = new TextBox { Tag = "Nhập mã hoặc tên bệnh nhân", Style = (Style)FindResource("DoctorInput") }; searchPanel.Children.Add(filter);
        candidatePanel.Children.Add(new TextBlock { Text = "Bệnh nhân · lịch khám đủ điều kiện", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(82, 111, 148)), Margin = new Thickness(0, 0, 0, 6) });
        var candidates = new ComboBox { MinHeight = 44, DisplayMemberPath = "Display", Style = (Style)FindResource("DoctorSelect") }; candidatePanel.Children.Add(candidates);
        Grid.SetColumn(candidatePanel, 2); selectors.Children.Add(searchPanel); selectors.Children.Add(candidatePanel); body.Children.Add(selectors);
        var candidateNotice = new TextBlock { Text = "Chỉ hiển thị lịch đã đến giờ, được xác nhận và chưa có hồ sơ bệnh án.", FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(111, 134, 160)), Margin = new Thickness(0, 0, 0, 12) }; body.Children.Add(candidateNotice);
        async Task LoadCandidates()
        {
            candidates.ItemsSource = await Service.GetRecordCandidatesAsync(filter.Text);
            candidateNotice.Text = candidates.Items.Count == 0
                ? "Không có lịch khám đủ điều kiện để lập hồ sơ."
                : $"Có {candidates.Items.Count} lịch khám đủ điều kiện.";
            if (_appointmentForRecord is Guid appointmentId)
            {
                candidates.SelectedItem = candidates.Items.Cast<DoctorRecordCandidate>().FirstOrDefault(c => c.AppointmentId == appointmentId);
                _appointmentForRecord = null;
            }
        }
        var treatmentTitle = Section("Thông tin khám và điều trị"); treatmentTitle.Margin = new Thickness(0, 4, 0, 8); body.Children.Add(treatmentTitle);
        var diagnosis = Field(body, "Chẩn đoán *", "", true); var prescription = Field(body, "Đơn thuốc", "", true); var notes = Field(body, "Ghi chú điều trị", "", true);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
        buttons.Children.Add(Button("Lưu nháp", async () => await Save(false), false)); buttons.Children.Add(Button("Lưu hồ sơ", async () => await Save(true), true)); body.Children.Add(buttons);
        await LoadCandidates();
        var searchTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        searchTimer.Tick += async (_, _) => { searchTimer.Stop(); await RunAsync(LoadCandidates); };
        filter.TextChanged += (_, _) => { searchTimer.Stop(); searchTimer.Start(); };
        return root;
        async Task Save(bool finalize)
        {
            if (candidates.SelectedItem is not DoctorRecordCandidate selected) { Notify("Chọn lịch khám trước khi lưu hồ sơ.", false); return; }
            try { await Service.SaveRecordAsync(selected.AppointmentId, diagnosis.Text, prescription.Text, notes.Text, finalize); await NavigateAsync("records"); Notify(finalize ? "Đã lưu và hoàn tất hồ sơ bệnh án." : "Đã lưu bản nháp hồ sơ bệnh án."); }
            catch (Exception ex) { Notify(DoctorService.GetMessage(ex), false); }
        }
    }

    private async Task<UIElement> BuildUpdateRecordsAsync()
    {
        var root = new StackPanel(); var card = Card(); root.Children.Add(card); var body = new StackPanel(); card.Child = body; body.Children.Add(Section("Danh sách hồ sơ bệnh án"));
        var grid = MakeGrid(); AddColumn(grid, "Mã hồ sơ", "Code", 125); AddColumn(grid, "Họ tên bệnh nhân", "PatientName", 220); AddColumn(grid, "Ngày khám", "DateLabel", 120); AddColumn(grid, "Trạng thái", "StatusLabel", 120);
        var rows = await Service.GetRecordsAsync(); grid.ItemsSource = rows; body.Children.Add(grid);
        body.Children.Add(new TextBlock { Text = "Chọn hồ sơ để xem thông tin hiện tại trước khi chỉnh sửa.", Foreground = Brushes.SlateGray, Margin = new Thickness(0, 10, 0, 14) });
        body.Children.Add(Button("Chọn hồ sơ và cập nhật", async () => { if (grid.SelectedItem is DoctorRecord record) await EditRecordAsync(record); }, true)); return root;
    }

    private Task EditRecordAsync(DoctorRecord record)
    {
        var window = Dialog("Cập nhật bệnh án · " + record.PatientName, 700); var body = new StackPanel { Margin = new Thickness(26) }; window.Content = body;
        AddDetail(body, "Bệnh nhân / ngày khám", $"{record.PatientName} · {record.DateLabel}"); AddDetail(body, "Trạng thái", record.StatusLabel);
        var diagnosis = Field(body, "Chẩn đoán *", record.Diagnosis, true); var prescription = Field(body, "Đơn thuốc", record.Prescription, true); var notes = Field(body, "Ghi chú điều trị", record.TreatmentNotes, true);
        body.Children.Add(Button("Lưu cập nhật", async () =>
        {
            try { await Service.SaveRecordAsync(record.AppointmentId, diagnosis.Text, prescription.Text, notes.Text, record.Status == "final"); window.Close(); await NavigateAsync("update"); Notify("Đã cập nhật hồ sơ bệnh án."); }
            catch (Exception ex) { Notify(DoctorService.GetMessage(ex), false); }
        }, true)); window.ShowDialog();
        return Task.CompletedTask;
    }

    private async Task<UIElement> BuildRecordSearchAsync()
    {
        var root = new StackPanel(); var card = Card(); root.Children.Add(card); var body = new StackPanel(); card.Child = body; body.Children.Add(Section("Tìm kiếm hồ sơ bệnh án"));
        var search = new TextBox { Tag = "Nhập mã, mã bệnh nhân hoặc tên bệnh nhân", MinWidth = 500, Margin = new Thickness(0, 0, 10, 12), Style = (Style)FindResource("DoctorInput") };
        var grid = MakeGrid(); AddColumn(grid, "Mã hồ sơ", "Code", 125); AddColumn(grid, "Mã bệnh nhân", "PatientCode", 135); AddColumn(grid, "Họ tên bệnh nhân", "PatientName", 220); AddColumn(grid, "Ngày khám", "DateLabel", 120); AddColumn(grid, "Trạng thái", "StatusLabel", 110);
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal }; toolbar.Children.Add(search); toolbar.Children.Add(Button("Tìm kiếm", async () => await RunAsync(async () => grid.ItemsSource = await Service.GetRecordsAsync(search.Text)), true)); body.Children.Add(toolbar);
        grid.ItemsSource = await Service.GetRecordsAsync(); body.Children.Add(grid);
        body.Children.Add(Button("Xem hồ sơ", () => { if (grid.SelectedItem is DoctorRecord record) ShowRecord(record); })); return root;
    }

    private void ShowAppointment(DoctorAppointment a)
    {
        var w = Dialog("Chi tiết lịch khám " + a.Code); var b = new StackPanel { Margin = new Thickness(26) }; w.Content = b;
        AddDetail(b, "Trạng thái", a.StatusLabel); AddDetail(b, "Bệnh nhân", $"{a.PatientName} · {a.PatientCode}"); AddDetail(b, "Ngày sinh / giới tính", $"{a.DateOfBirth:dd/MM/yyyy} · {a.Gender}"); AddDetail(b, "Ngày giờ khám", $"{a.DateLabel} · {a.TimeLabel}"); AddDetail(b, "Lý do khám / triệu chứng sơ bộ", a.Reason); AddDetail(b, "Điện thoại", a.Phone); AddDetail(b, "Email", a.Email);
        b.Children.Add(Button("Tạo hồ sơ bệnh án", async () => { _appointmentForRecord = a.Id; w.Close(); await NavigateAsync("create"); }, true)); w.ShowDialog();
    }

    private void ShowRecord(DoctorRecord r)
    {
        var w = Dialog("Hồ sơ bệnh án " + r.Code); var b = new StackPanel { Margin = new Thickness(26) }; w.Content = b;
        AddDetail(b, "Bệnh nhân", $"{r.PatientName} · {r.PatientCode}"); AddDetail(b, "Ngày khám", $"{r.DateLabel} · {r.Time:hh\\:mm}"); AddDetail(b, "Trạng thái", r.StatusLabel); AddDetail(b, "Chẩn đoán", r.Diagnosis); AddDetail(b, "Đơn thuốc", r.Prescription); AddDetail(b, "Ghi chú điều trị", r.TreatmentNotes); w.ShowDialog();
    }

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
