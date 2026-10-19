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
        var root = new StackPanel();
        var card = Card(); card.CornerRadius = new CornerRadius(14); card.Padding = new Thickness(26); root.Children.Add(card);
        var body = new StackPanel(); card.Child = body;
        body.Children.Add(Section("Danh sách hồ sơ bệnh án"));

        var search = new TextBox
        {
            Tag = "⌕   Tìm theo mã hồ sơ hoặc tên bệnh nhân", Style = (Style)FindResource("DoctorInput"),
            Margin = new Thickness(0, 0, 0, 16), MaxLength = 120
        };
        body.Children.Add(search);
        var allRows = await Service.GetRecordsAsync();

        var grid = MakeGrid();
        AddStarColumn(grid, "Mã hồ sơ", "Code", 1.0);
        AddStarColumn(grid, "Họ tên bệnh nhân", "PatientName", 1.4);
        AddStarColumn(grid, "Ngày khám", "DateLabel", 1.0);
        grid.Columns.Add(new DataGridTemplateColumn
        {
            Header = "Thao tác", Width = new DataGridLength(1.0, DataGridLengthUnitType.Star),
            CellTemplate = RecordActionTemplate("Chọn hồ sơ", (_, e) =>
            {
                if ((e.OriginalSource as FrameworkElement)?.DataContext is DoctorRecord selected)
                {
                    _selectedRecord = selected;
                    _ = NavigateAsync("update-detail");
                }
            })
        });
        grid.MinHeight = 220; grid.MaxHeight = 440; grid.Margin = new Thickness(0);
        body.Children.Add(RecordTableFrame(grid));
        var empty = new TextBlock
        {
            Text = "Chưa có hồ sơ bệnh án.", Foreground = new SolidColorBrush(Color.FromRgb(111, 134, 160)),
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 0)
        };
        body.Children.Add(empty);
        body.Children.Add(new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(222, 234, 247)), BorderThickness = new Thickness(0, 1, 0, 0),
            Margin = new Thickness(0, 18, 0, 0), Padding = new Thickness(2, 14, 0, 0),
            Child = new TextBlock
            {
                Text = "Chọn hồ sơ để xem thông tin hiện tại trước khi chỉnh sửa.\nCó thể cập nhật Chẩn đoán, Đơn thuốc và Ghi chú điều trị theo UC-15.",
                Foreground = new SolidColorBrush(Color.FromRgb(103, 130, 162)), FontSize = 12, TextWrapping = TextWrapping.Wrap
            }
        });

        void LoadAsync()
        {
            var rows = FilterRecords(allRows, search.Text);
            grid.ItemsSource = rows;
            empty.Text = rows.Count == 0 && string.IsNullOrWhiteSpace(search.Text)
                ? "Chưa có hồ sơ bệnh án." : "Không tìm thấy hồ sơ phù hợp.";
            empty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        timer.Tick += (_, _) => { timer.Stop(); LoadAsync(); };
        search.TextChanged += (_, _) => { timer.Stop(); timer.Start(); };
        LoadAsync();
        return root;
    }

    private UIElement BuildUpdateRecordDetail()
    {
        if (_selectedRecord is not DoctorRecord record)
            return new TextBlock { Text = "Không tìm thấy hồ sơ. Hãy quay lại danh sách.", Foreground = new SolidColorBrush(Color.FromRgb(111, 134, 160)) };

        var card = Card(); card.CornerRadius = new CornerRadius(14); card.Padding = new Thickness(26);
        var body = new StackPanel(); card.Child = body;
        body.Children.Add(Section("Thông tin hồ sơ bệnh án"));
        var fields = new Grid();
        fields.ColumnDefinitions.Add(new ColumnDefinition()); fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) }); fields.ColumnDefinitions.Add(new ColumnDefinition());
        for (var i = 0; i < 3; i++) fields.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        AddProfileField(fields, "Mã hồ sơ", record.Code, 0, 0); AddProfileField(fields, "Trạng thái", record.StatusLabel, 0, 2);
        AddProfileField(fields, "Họ tên bệnh nhân", record.PatientName, 1, 0); AddProfileField(fields, "Mã bệnh nhân", record.PatientCode, 1, 2);
        AddProfileField(fields, "Ngày khám", record.DateLabel, 2, 0);
        body.Children.Add(fields);
        var diagnosis = Field(body, "Chẩn đoán *", record.Diagnosis, true);
        var prescription = Field(body, "Đơn thuốc", record.Prescription, true);
        var notes = Field(body, "Ghi chú điều trị", record.TreatmentNotes, true);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        actions.Children.Add(Button("Quay lại", async () => await NavigateAsync("update")));
        if (record.Status == "final")
        {
            actions.Children.Add(Button("Lưu cập nhật", async () => await SaveAsync(finalize: true), true));
        }
        else
        {
            actions.Children.Add(Button("Lưu nháp", async () => await SaveAsync(finalize: false)));
            actions.Children.Add(Button("Lưu hồ sơ", async () => await SaveAsync(finalize: true), true));
        }
        body.Children.Add(actions);

        async Task SaveAsync(bool finalize)
        {
            try
            {
                await Service.SaveRecordAsync(record.AppointmentId, diagnosis.Text, prescription.Text, notes.Text, finalize);
                await NavigateAsync("update");
                Notify(finalize ? "Đã hoàn tất hồ sơ bệnh án." : "Đã lưu bản nháp hồ sơ bệnh án.");
            }
            catch (Exception ex) { Notify(DoctorService.GetMessage(ex), false); }
        }
        return card;
    }

    private async Task<UIElement> BuildRecordSearchAsync()
    {
        var root = new StackPanel(); var card = Card(); card.CornerRadius = new CornerRadius(14); card.Padding = new Thickness(26); root.Children.Add(card);
        var body = new StackPanel(); card.Child = body; body.Children.Add(Section("Tìm kiếm hồ sơ bệnh án"));
        var search = new TextBox { Tag = "⌕   Nhập tên, mã bệnh nhân hoặc mã hồ sơ", Style = (Style)FindResource("DoctorInput"), MaxLength = 120 };
        var grid = MakeGrid();
        AddStarColumn(grid, "Mã bệnh nhân", "PatientCode", 1.0);
        AddStarColumn(grid, "Họ và tên bệnh nhân", "PatientName", 1.8);
        grid.Columns.Add(new DataGridTemplateColumn
        {
            Header = "Thao tác", Width = new DataGridLength(1.0, DataGridLengthUnitType.Star),
            CellTemplate = RecordActionTemplate("Xem hồ sơ", (_, e) =>
            {
                if ((e.OriginalSource as FrameworkElement)?.DataContext is DoctorRecord selected)
                {
                    _selectedRecord = selected;
                    _ = NavigateAsync("record-detail");
                }
            })
        });
        grid.MinHeight = 220; grid.MaxHeight = 440; grid.Margin = new Thickness(0);
        var empty = new TextBlock
        {
            Text = "Nhập thông tin để tìm hồ sơ bệnh án.", Foreground = new SolidColorBrush(Color.FromRgb(111, 134, 160)),
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 0)
        };
        var allRows = await Service.GetRecordsAsync();
        void LoadResults()
        {
            var rows = FilterRecords(allRows, search.Text);
            grid.ItemsSource = rows;
            empty.Text = rows.Count == 0 ? "Không tìm thấy hồ sơ bệnh án phù hợp." : "";
            empty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        var searchButton = Button("⌕   Tìm kiếm", async () => await RunAsync(() => { LoadResults(); return Task.CompletedTask; }), true);
        searchButton.MinWidth = 145; searchButton.Margin = new Thickness(10, 0, 0, 0);
        var toolbar = new Grid { Margin = new Thickness(0, 0, 0, 18) };
        toolbar.ColumnDefinitions.Add(new ColumnDefinition()); toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(searchButton, 1); toolbar.Children.Add(search); toolbar.Children.Add(searchButton); body.Children.Add(toolbar);
        body.Children.Add(Section("Danh sách kết quả"));
        body.Children.Add(RecordTableFrame(grid));
        body.Children.Add(empty);
        LoadResults();
        return root;
    }

    private UIElement BuildRecordDetail()
    {
        if (_selectedRecord is not DoctorRecord record)
            return new TextBlock { Text = "Không tìm thấy hồ sơ. Hãy quay lại danh sách tra cứu.", Foreground = new SolidColorBrush(Color.FromRgb(111, 134, 160)) };
        var card = Card(); card.CornerRadius = new CornerRadius(14); card.Padding = new Thickness(26);
        var body = new StackPanel(); card.Child = body; body.Children.Add(Section("Thông tin hồ sơ bệnh án"));
        var fields = new Grid();
        fields.ColumnDefinitions.Add(new ColumnDefinition()); fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) }); fields.ColumnDefinitions.Add(new ColumnDefinition());
        for (var i = 0; i < 3; i++) fields.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        AddProfileField(fields, "Mã hồ sơ", record.Code, 0, 0); AddProfileField(fields, "Trạng thái", record.StatusLabel, 0, 2);
        AddProfileField(fields, "Họ và tên bệnh nhân", record.PatientName, 1, 0); AddProfileField(fields, "Mã bệnh nhân", record.PatientCode, 1, 2);
        AddProfileField(fields, "Ngày khám", record.DateLabel, 2, 0); AddProfileField(fields, "Giờ khám", $"{record.Time:hh\\:mm}", 2, 2);
        body.Children.Add(fields);
        AddProfileFieldToPanel(body, "Chẩn đoán", record.Diagnosis);
        AddProfileFieldToPanel(body, "Đơn thuốc", record.Prescription);
        AddProfileFieldToPanel(body, "Ghi chú điều trị", record.TreatmentNotes);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        actions.Children.Add(Button("Quay lại", async () => await NavigateAsync("records")));
        body.Children.Add(actions);
        return card;
    }

    private DataTemplate RecordActionTemplate(string label, RoutedEventHandler onClick)
    {
        var button = new FrameworkElementFactory(typeof(Button));
        button.SetValue(ContentControl.ContentProperty, label);
        button.SetValue(Control.PaddingProperty, new Thickness(12, 7, 12, 7));
        button.SetValue(FrameworkElement.MarginProperty, new Thickness(3));
        button.SetValue(Control.BackgroundProperty, Brushes.White);
        button.SetValue(Control.ForegroundProperty, new SolidColorBrush(Color.FromRgb(22, 116, 232)));
        button.SetValue(Control.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(187, 215, 246)));
        button.SetValue(Control.BorderThicknessProperty, new Thickness(1));
        button.SetValue(Control.CursorProperty, System.Windows.Input.Cursors.Hand);
        button.SetValue(Control.TemplateProperty, FindResource("DoctorActionButton"));
        button.AddHandler(System.Windows.Controls.Button.ClickEvent, onClick);
        return new DataTemplate { VisualTree = button };
    }

    private Border RecordTableFrame(DataGrid grid) => new()
    {
        BorderBrush = new SolidColorBrush(Color.FromRgb(220, 232, 246)), BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(8), Background = Brushes.White, Child = grid, ClipToBounds = true
    };

    private static void AddStarColumn(DataGrid grid, string title, string path, double weight) =>
        grid.Columns.Add(new DataGridTextColumn { Header = title, Binding = new Binding(path), Width = new DataGridLength(weight, DataGridLengthUnitType.Star) });

    private static List<DoctorRecord> FilterRecords(IEnumerable<DoctorRecord> records, string query)
    {
        var value = query.Trim();
        if (value.Length == 0) return records.ToList();
        return records.Where(record => record.Code.Contains(value, StringComparison.OrdinalIgnoreCase)
            || record.PatientName.Contains(value, StringComparison.CurrentCultureIgnoreCase)
            || (record.PatientCode?.Contains(value, StringComparison.OrdinalIgnoreCase) ?? false)
            || record.Id.ToString().Contains(value, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private static void AddProfileFieldToPanel(Panel panel, string label, string? value)
    {
        var field = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        field.Children.Add(new TextBlock { Text = label, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(82, 111, 148)), Margin = new Thickness(0, 0, 0, 6) });
        field.Children.Add(new Border { Background = new SolidColorBrush(Color.FromRgb(247, 250, 254)), BorderBrush = new SolidColorBrush(Color.FromRgb(216, 230, 246)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Padding = new Thickness(12), Child = new TextBlock { Text = string.IsNullOrWhiteSpace(value) ? "—" : value, Foreground = new SolidColorBrush(Color.FromRgb(45, 69, 99)), TextWrapping = TextWrapping.Wrap } });
        panel.Children.Add(field);
    }

    private void ShowAppointment(DoctorAppointment a)
    {
        var w = Dialog("Chi tiết lịch khám " + a.Code); var b = new StackPanel { Margin = new Thickness(26) }; w.Content = b;
        AddDetail(b, "Trạng thái", a.StatusLabel); AddDetail(b, "Bệnh nhân", $"{a.PatientName} · {a.PatientCode}"); AddDetail(b, "Ngày sinh / giới tính", $"{a.DateOfBirth:dd/MM/yyyy} · {a.Gender}"); AddDetail(b, "Ngày giờ khám", $"{a.DateLabel} · {a.TimeLabel}"); AddDetail(b, "Lý do khám / triệu chứng sơ bộ", a.Reason); AddDetail(b, "Điện thoại", a.Phone); AddDetail(b, "Email", a.Email);
        b.Children.Add(Button("Tạo hồ sơ bệnh án", async () => { _appointmentForRecord = a.Id; w.Close(); await NavigateAsync("create"); }, true)); w.ShowDialog();
    }

}
