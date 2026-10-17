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

public partial class AppointmentSearchPage : UserControl
{
    private readonly ReceptionistShell _shell;
    private List<ReceptionistAppointment> _items = [];
    private bool _ready;

    private static readonly Dictionary<string, string> Statuses = new()
    {
        [""] = "Tất cả trạng thái",
        ["pending"] = "Chờ xác nhận",
        ["confirmed"] = "Đã xác nhận",
        ["cancelled"] = "Đã hủy",
        ["completed"] = "Đã khám",
        ["rejected"] = "Từ chối"
    };

    private static readonly Dictionary<string, string> SearchCriteria = new()
    {
        ["doctor"] = "Theo bác sĩ",
        ["patient"] = "Theo bệnh nhân",
        ["date_range"] = "Theo khoảng ngày"
    };

    private static readonly Dictionary<string, string> CriteriaHints = new()
    {
        ["doctor"] = "Nhập tên bác sĩ",
        ["patient"] = "Nhập tên, mã hoặc SĐT bệnh nhân",
        ["date_range"] = "Nhập ngày (dd/MM/yyyy) hoặc khoảng (dd/MM/yyyy - dd/MM/yyyy)"
    };

    public AppointmentSearchPage(ReceptionistShell shell)
    {
        _shell = shell;
        InitializeComponent();

        StatusInput.ItemsSource = Statuses;
        StatusInput.DisplayMemberPath = "Value";
        StatusInput.SelectedValuePath = "Key";
        StatusInput.SelectedIndex = 0;

        CriteriaInput.ItemsSource = SearchCriteria;
        CriteriaInput.DisplayMemberPath = "Value";
        CriteriaInput.SelectedValuePath = "Key";
        CriteriaInput.SelectedIndex = 0;

        UpdateCriteriaHint();
        _ready = true;
    }

    public async Task LoadAsync()
    {
        _items = await _shell.Service.GetAppointmentsAsync();
        Filter();
    }

    private void QuickSearch_Changed(object sender, TextChangedEventArgs e)
    {
        if (_ready) Filter();
    }

    private void Status_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_ready) Filter();
    }

    private void Criteria_Changed(object sender, SelectionChangedEventArgs e)
    {
        UpdateCriteriaHint();
        if (_ready) Filter();
    }

    private void CriteriaValue_Changed(object sender, TextChangedEventArgs e)
    {
        if (_ready) Filter();
    }

    private void Search_Click(object sender, RoutedEventArgs e)
    {
        if (_ready) Filter();
    }

    private void UpdateCriteriaHint()
    {
        if (CriteriaValueInput == null) return;
        var criteria = CriteriaInput.SelectedValue as string ?? "doctor";
        CriteriaValueInput.Tag = CriteriaHints.GetValueOrDefault(criteria, "Nhập thông tin tìm kiếm");
    }

    private void Filter()
    {
        var status = StatusInput.SelectedValue as string ?? "";
        var quick = QuickSearchInput.Text.Trim();
        var criteria = CriteriaInput.SelectedValue as string ?? "doctor";
        var criteriaText = CriteriaValueInput.Text.Trim();

        var rows = _items.Where(a =>
            MatchesStatus(a, status) &&
            MatchesQuickSearch(a, quick) &&
            MatchesCriteria(a, criteria, criteriaText)
        ).ToList();

        AppointmentsTable.ItemsSource = rows;
        EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Text = _items.Count == 0
            ? "Hệ thống chưa có lịch khám nào."
            : "Không tìm thấy lịch khám phù hợp với điều kiện tra cứu.";
    }

    private static bool MatchesStatus(ReceptionistAppointment a, string status) =>
        string.IsNullOrEmpty(status) ||
        a.Status == status ||
        (status == "cancelled" && a.Status is "cancelled" or "canceled");

    private static bool MatchesQuickSearch(ReceptionistAppointment a, string quick)
    {
        if (string.IsNullOrEmpty(quick)) return true;
        return ContainsVi(a.Code, quick) ||
               a.Id.ToString().Contains(quick, StringComparison.OrdinalIgnoreCase) ||
               ContainsVi(a.PatientName, quick) ||
               ContainsVi(a.PatientCode ?? "", quick) ||
               ContainsVi(a.PatientPhone ?? "", quick);
    }

    private static bool MatchesCriteria(ReceptionistAppointment a, string criteria, string text)
    {
        if (string.IsNullOrEmpty(text)) return true;
        return criteria switch
        {
            "doctor" => ContainsVi(a.DoctorName, text) || ContainsVi(a.Specialty, text),
            "patient" => ContainsVi(a.PatientName, text) ||
                         ContainsVi(a.PatientCode ?? "", text) ||
                         ContainsVi(a.PatientPhone ?? "", text),
            "date_range" => MatchesDateOrRange(a.Date, a.DateLabel, text),
            _ => true
        };
    }

    private static bool MatchesDateOrRange(DateTime date, string dateLabel, string text)
    {
        var parts = text.Split(['-', '~', 'đ', 'ế', 'n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length >= 2 && TryParseDate(parts[0], out var from) && TryParseDate(parts[^1], out var to))
        {
            if (from > to) (from, to) = (to, from);
            return date.Date >= from.Date && date.Date <= to.Date;
        }
        if (TryParseDate(text, out var exact))
            return date.Date == exact.Date;

        return dateLabel.Contains(text, StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryParseDate(string input, out DateTime date) =>
        DateTime.TryParseExact(input.Trim(), ["dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd"],
            CultureInfo.GetCultureInfo("vi-VN"), DateTimeStyles.None, out date);

    private static bool ContainsVi(string source, string keyword) =>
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
            ItemsControl.ContainerFromElement(AppointmentsTable, source) is DataGridRow row &&
            row.Item is ReceptionistAppointment item)
        {
            ShowDetail(item);
        }
    }

    private void ShowDetail(ReceptionistAppointment item)
    {
        var dialog = ReceptionistUi.Dialog(this, "Chi tiết lịch khám");
        var body = ReceptionistUi.DialogBody(dialog, "Chi tiết lịch khám");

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

        if (!string.IsNullOrEmpty(item.CancellationReason))
            ReceptionistUi.Detail(body, "Lý do hủy", item.CancellationReason);

        if (item.CanConfirm)
        {
            body.Children.Add(ReceptionistUi.Button("Xác nhận lịch khám", async () =>
            {
                dialog.Close();
                await ConfirmAsync(item);
            }, primary: true));
        }

        if (item.CanCancel)
        {
            body.Children.Add(ReceptionistUi.Button("Hủy lịch khám", async () =>
            {
                dialog.Close();
                await CancelAsync(item);
            }));
        }

        body.Children.Add(ReceptionistUi.Button("Đóng", () => dialog.Close()));
        dialog.ShowDialog();
    }

    private async Task ConfirmAsync(ReceptionistAppointment item) =>
        await _shell.RunAsync(async () =>
        {
            await _shell.Service.ConfirmAppointmentAsync(item.Id);
            await LoadAsync();
            _shell.Notify($"Đã xác nhận lịch hẹn {item.Code}.");
        });

    private async Task CancelAsync(ReceptionistAppointment item)
    {
        var dialog = ReceptionistUi.Dialog(this, "Xác nhận hủy lịch khám", 530);
        var body = ReceptionistUi.DialogBody(dialog, "Xác nhận hủy lịch khám");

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
                _shell.Notify($"Đã hủy lịch khám {item.Code}.");
            });
        }
    }
}