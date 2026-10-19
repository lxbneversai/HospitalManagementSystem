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

}