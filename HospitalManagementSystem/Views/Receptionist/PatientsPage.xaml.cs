using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using HospitalManagementSystem.Models.Patient;
using HospitalManagementSystem.Models.Receptionist;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.Views.Receptionist;

public partial class PatientsPage : UserControl
{
    private readonly ReceptionistShell? _shell;
    private List<ReceptionistPatient> _items = [];
    private bool _ready;

    private static readonly string[] Genders = ["Nam", "Nữ", "Khác"];

    public PatientsPage()
    {
        InitializeComponent();
        _ready = true;
    }

    public PatientsPage(ReceptionistShell shell) : this()
    {
        _shell = shell;
    }

    public async Task LoadAsync()
    {
        if (_shell is null) return;
        _items = await _shell.Service.GetPatientsAsync();
        Filter();
    }

    private void Search_Changed(object sender, TextChangedEventArgs e)
    {
        if (_ready) Filter();
    }

    private void Filter()
    {
        var search = SearchInput.Text.Trim();
        var rows = _items.Where(p =>
            string.IsNullOrEmpty(search) ||
            ContainsVi(p.FullName, search) ||
            ContainsVi(p.Phone, search) ||
            ContainsVi(p.CodeDisplay, search) ||
            p.Id.ToString().Contains(search, StringComparison.OrdinalIgnoreCase)
        ).ToList();

        PatientsTable.ItemsSource = rows;
        EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Text = _items.Count == 0
            ? "Hệ thống chưa có hồ sơ bệnh nhân nào. Nhấn '+ Tạo bệnh nhân mới' để thêm."
            : "Không tìm thấy bệnh nhân phù hợp với từ khóa tra cứu.";
    }

    private static bool ContainsVi(string? source, string keyword) =>
        !string.IsNullOrEmpty(source) &&
        CultureInfo.GetCultureInfo("vi-VN").CompareInfo.IndexOf(
            source, keyword, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;

    private void Detail_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is ReceptionistPatient item)
            ShowDetail(item);
    }

    private void Table_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source &&
            ItemsControl.ContainerFromElement(PatientsTable, source) is DataGridRow row &&
            row.Item is ReceptionistPatient item)
        {
            ShowDetail(item);
        }
    }

    private async void CreatePatient_Click(object sender, RoutedEventArgs e)
    {
        await ShowPatientFormDialogAsync(existing: null);
    }

    private void ShowDetail(ReceptionistPatient item)
    {
        var dialog = ReceptionistUi.Dialog(this, "Chi tiết hồ sơ bệnh nhân");
        var body = ReceptionistUi.DialogBody(dialog, "Chi tiết hồ sơ bệnh nhân");

        ReceptionistUi.Detail(body, "Mã bệnh nhân", item.CodeDisplay);
        ReceptionistUi.Detail(body, "Họ và tên", item.FullName);
        ReceptionistUi.Detail(body, "Ngày sinh", item.DateOfBirthLabel);
        ReceptionistUi.Detail(body, "Giới tính", item.Gender);
        ReceptionistUi.Detail(body, "Số điện thoại", item.Phone);
        ReceptionistUi.Detail(body, "Email", item.Email);
        ReceptionistUi.Detail(body, "Địa chỉ", item.Address);
        ReceptionistUi.Detail(body, "Tiền sử bệnh", item.MedicalHistory);

        body.Children.Add(ReceptionistUi.Button("Cập nhật thông tin", async () =>
        {
            dialog.Close();
            await ShowPatientFormDialogAsync(item);
        }, primary: true));

        body.Children.Add(ReceptionistUi.Button("Đóng", () => dialog.Close()));
        dialog.ShowDialog();
    }

    private async Task ShowPatientFormDialogAsync(ReceptionistPatient? existing)
    {
        if (_shell is null) return;

        var isEdit = existing is not null;
        var title = isEdit ? "Cập nhật thông tin bệnh nhân" : "Tạo bệnh nhân mới";
        var dialog = ReceptionistUi.Dialog(this, title, 580);
        var body = ReceptionistUi.DialogBody(dialog, title);

        TextBox AddInput(string label, string? initialValue, string hint, int maxLength = 200, bool multiline = false)
        {
            body.Children.Add(new TextBlock { Text = label, Style = (Style)FindResource("PatientLabel"), Margin = new Thickness(0, 12, 0, 6) });
            var box = new TextBox
            {
                Style = (Style)FindResource("PatientInput"),
                Text = initialValue ?? "",
                Tag = hint,
                MaxLength = maxLength,
                AcceptsReturn = multiline,
                TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
                MinHeight = multiline ? 80 : 45
            };
            body.Children.Add(box);
            return box;
        }

        var fullNameBox = AddInput("Họ và tên *", existing?.FullName, "Nhập họ và tên bệnh nhân", 150);

        // Ngày sinh + Giới tính trên cùng 1 hàng
        var dobGenderGrid = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        dobGenderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        dobGenderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        dobGenderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var dobPanel = new StackPanel();
        dobPanel.Children.Add(new TextBlock { Text = "Ngày sinh *", Style = (Style)FindResource("PatientLabel"), Margin = new Thickness(0, 0, 0, 6) });
        var dobPicker = new DatePicker
        {
            SelectedDate = existing?.DateOfBirth ?? new DateTime(1995, 1, 1),
            DisplayDateEnd = HospitalClock.Today,
            MinHeight = 44,
            FontSize = 14,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        dobPanel.Children.Add(dobPicker);
        Grid.SetColumn(dobPanel, 0);
        dobGenderGrid.Children.Add(dobPanel);

        var genderPanel = new StackPanel();
        genderPanel.Children.Add(new TextBlock { Text = "Giới tính *", Style = (Style)FindResource("PatientLabel"), Margin = new Thickness(0, 0, 0, 6) });
        var genderBox = new ComboBox
        {
            Style = (Style)FindResource("PatientSelect"),
            ItemsSource = Genders,
            SelectedItem = existing is not null && Genders.Contains(existing.Gender) ? existing.Gender : Genders[0]
        };
        genderPanel.Children.Add(genderBox);
        Grid.SetColumn(genderPanel, 2);
        dobGenderGrid.Children.Add(genderPanel);

        body.Children.Add(dobGenderGrid);

        var phoneBox = AddInput("Số điện thoại *", existing?.Phone, "Nhập số điện thoại liên hệ", 20);
        var emailBox = AddInput("Email", existing?.Email, "Nhập địa chỉ email (không bắt buộc)", 150);
        var addressBox = AddInput("Địa chỉ", existing?.Address, "Nhập địa chỉ cư trú", 500);
        var historyBox = AddInput("Tiền sử bệnh ban đầu", existing?.MedicalHistory, "Nhập tiền sử bệnh (nếu có)", 1000, multiline: true);

        var error = new TextBlock
        {
            Foreground = System.Windows.Media.Brushes.Firebrick,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 12, 0, 0)
        };
        body.Children.Add(error);

        var saving = false;
        var submit = ReceptionistUi.Button(isEdit ? "Lưu thay đổi" : "Tạo hồ sơ", () => { }, primary: true);
        submit.Click += async (_, _) =>
        {
            if (saving) return;
            if (dobPicker.SelectedDate is not DateTime dob)
            {
                error.Text = "Vui lòng chọn ngày sinh hợp lệ.";
                return;
            }

            saving = true;
            body.IsEnabled = false;
            error.Text = "";
            try
            {
                var gender = genderBox.SelectedItem as string ?? "Khác";
                if (isEdit && existing is not null)
                {
                    await _shell.Service.UpdatePatientAsync(
                        existing.Id, fullNameBox.Text, dob, gender,
                        phoneBox.Text, emailBox.Text, addressBox.Text, historyBox.Text);
                }
                else
                {
                    await _shell.Service.CreatePatientAsync(
                        fullNameBox.Text, dob, gender,
                        phoneBox.Text, emailBox.Text, addressBox.Text, historyBox.Text);
                }

                saving = false;
                dialog.DialogResult = true;
            }
            catch (Exception ex)
            {
                error.Text = ReceptionistErrors.GetMessage(ex);
            }
            finally
            {
                saving = false;
                body.IsEnabled = true;
            }
        };

        body.Children.Add(submit);
        body.Children.Add(ReceptionistUi.Button("Hủy", () => dialog.Close()));
        dialog.Closing += (_, args) => { if (saving) args.Cancel = true; };

        if (dialog.ShowDialog() == true)
        {
            await _shell.RunAsync(async () =>
            {
                await LoadAsync();
                _shell.Notify(isEdit ? "Đã cập nhật hồ sơ bệnh nhân." : "Đã tạo hồ sơ bệnh nhân mới.");
            });
        }
    }
}
