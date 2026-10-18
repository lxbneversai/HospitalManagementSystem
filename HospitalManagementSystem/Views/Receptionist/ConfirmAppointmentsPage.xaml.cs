using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using HospitalManagementSystem.Models.Receptionist;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.Views.Receptionist;

public partial class ConfirmAppointmentsPage : UserControl
{
    private readonly ReceptionistShell? _shell;
    private List<ReceptionistAppointment> _items = [];
    private bool _ready;

    public ConfirmAppointmentsPage()
    {
        InitializeComponent();
        _ready = true;
    }

    public ConfirmAppointmentsPage(ReceptionistShell shell) : this()
    {
        _shell = shell;
    }

    public async Task LoadAsync()
    {
        if (_shell is null) return;
        var all = await _shell.Service.GetAppointmentsAsync();
        _items = all.Where(a => a.Status == "pending").ToList();
        Filter();
    }

    private void Search_Changed(object sender, TextChangedEventArgs e)
    {
        if (_ready) Filter();
    }

    private void Filter()
    {
        var search = SearchInput.Text.Trim();
        var rows = _items.Where(a =>
            string.IsNullOrEmpty(search) ||
            ContainsVi(a.PatientName, search) ||
            ContainsVi(a.PatientCode ?? "", search) ||
            ContainsVi(a.Code, search) ||
            a.Id.ToString().Contains(search, StringComparison.OrdinalIgnoreCase)
        ).ToList();

        PendingTable.ItemsSource = rows;
        EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Text = _items.Count == 0
            ? "Hiện không có lịch hẹn nào đang chờ xác nhận."
            : "Không tìm thấy lịch chờ xác nhận phù hợp với từ khóa.";
    }

    private static bool ContainsVi(string? source, string keyword) =>
        !string.IsNullOrEmpty(source) &&
        CultureInfo.GetCultureInfo("vi-VN").CompareInfo.IndexOf(
            source, keyword, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;

    private void Detail_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is ReceptionistAppointment item)
            ShowDetail(item);
    }

    private void Table_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source &&
            ItemsControl.ContainerFromElement(PendingTable, source) is DataGridRow row &&
            row.Item is ReceptionistAppointment item)
        {
            ShowDetail(item);
        }
    }

    private void ShowDetail(ReceptionistAppointment item)
    {
        var dialog = ReceptionistUi.Dialog(this, "Xác nhận lịch khám");
        var body = ReceptionistUi.DialogBody(dialog, "Chi tiết lịch chờ xác nhận");

        ReceptionistUi.Detail(body, "Mã lịch hẹn", item.Code);
        ReceptionistUi.Detail(body, "Trạng thái", item.StatusLabel);
        ReceptionistUi.Detail(body, "Bệnh nhân", string.IsNullOrWhiteSpace(item.PatientCode)
            ? item.PatientName
            : $"{item.PatientName} ({item.PatientCode})");
        ReceptionistUi.Detail(body, "Số điện thoại bệnh nhân", item.PatientPhone);
        ReceptionistUi.Detail(body, "Bác sĩ", item.DoctorName);
        ReceptionistUi.Detail(body, "Chuyên khoa", item.Specialty);
        ReceptionistUi.Detail(body, "Ngày và giờ khám", $"{item.DateLabel} lúc {item.TimeLabel} (giờ Việt Nam)");
        ReceptionistUi.Detail(body, "Lý do khám / Triệu chứng sơ bộ", item.Reason);

        body.Children.Add(ReceptionistUi.Button("Xác nhận lịch khám", async () =>
        {
            dialog.Close();
            await ConfirmAsync(item);
        }, primary: true));

        if (item.CanCancel)
        {
            body.Children.Add(ReceptionistUi.Button("Từ chối / Hủy lịch", async () =>
            {
                dialog.Close();
                await CancelAsync(item);
            }));
        }

        body.Children.Add(ReceptionistUi.Button("Quay lại", () => dialog.Close()));
        dialog.ShowDialog();
    }

    private async Task ConfirmAsync(ReceptionistAppointment item)
    {
        if (_shell is null) return;
        await _shell.RunAsync(async () =>
        {
            await _shell.Service.ConfirmAppointmentAsync(item.Id);
            await LoadAsync();
            _shell.Notify($"Đã xác nhận lịch khám {item.Code} cho bệnh nhân {item.PatientName}.");
        });
    }

    private async Task CancelAsync(ReceptionistAppointment item)
    {
        if (_shell is null) return;

        var dialog = ReceptionistUi.Dialog(this, "Hủy lịch chờ xác nhận", 530);
        var body = ReceptionistUi.DialogBody(dialog, "Hủy lịch chờ xác nhận");

        ReceptionistUi.Detail(body, "Lịch sẽ hủy", $"{item.Code} — {item.PatientName} ({item.DateLabel} {item.TimeLabel})");
        body.Children.Add(new TextBlock { Text = "Lý do hủy *", Margin = new Thickness(0, 18, 0, 8) });

        var reason = new TextBox
        {
            Style = (Style)FindResource("PatientInput"),
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 90,
            MaxLength = 1000
        };
        body.Children.Add(reason);

        var error = new TextBlock
        {
            Foreground = System.Windows.Media.Brushes.Firebrick,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 12, 0, 0)
        };
        body.Children.Add(error);

        var saving = false;
        var submit = ReceptionistUi.Button("Xác nhận hủy", () => { }, primary: true);
        submit.Click += async (_, _) =>
        {
            if (saving) return;
            saving = true;
            body.IsEnabled = false;
            error.Text = "";
            try
            {
                await _shell.Service.CancelAppointmentAsync(item.Id, reason.Text);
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
        body.Children.Add(ReceptionistUi.Button("Quay lại", () => dialog.Close()));
        dialog.Closing += (_, args) => { if (saving) args.Cancel = true; };

        if (dialog.ShowDialog() == true)
        {
            await _shell.RunAsync(async () =>
            {
                await LoadAsync();
                _shell.Notify($"Đã hủy lịch hẹn {item.Code}.");
            });
        }
    }
}