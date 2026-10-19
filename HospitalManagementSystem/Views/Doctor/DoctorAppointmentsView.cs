using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Controls.Primitives;
using HospitalManagementSystem.Models.Doctor;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.Views.Doctor;

public partial class DoctorShell
{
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

}