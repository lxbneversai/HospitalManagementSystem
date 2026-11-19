using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using HospitalManagementSystem.Models.Receptionist;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.Views.Receptionist;

internal static class ReceptionistUi
{
    private static readonly CompareInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN").CompareInfo;

    public static bool Contains(string? value, string query) =>
        !string.IsNullOrEmpty(value) &&
        Vietnamese.IndexOf(NormalizeVietnameseD(value), NormalizeVietnameseD(query),
            CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;

    private static string NormalizeVietnameseD(string value) => value.Replace('đ', 'd').Replace('Đ', 'D');

    public static bool MatchesAppointment(ReceptionistAppointment item, string query) =>
        query.Length == 0 || Contains(item.Code, query) || Contains(item.PatientName, query) ||
        Contains(item.PatientCode, query) || MatchesPhone(item.PatientPhone, query) ||
        item.Id.ToString().Contains(query, StringComparison.OrdinalIgnoreCase);

    public static bool MatchesPhone(string? value, string query)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var digits = AuthValidation.NormalizePhone(query);
        if (!digits.Any(char.IsAsciiDigit)) return false;

        static string LocalNumber(string phone) => phone.StartsWith("+84", StringComparison.Ordinal) ? "0" + phone[3..] : phone;
        return LocalNumber(AuthValidation.NormalizePhone(value)).Contains(LocalNumber(digits), StringComparison.Ordinal);
    }

    public static bool TryReadDate(string input, out DateTime? date)
    {
        input = input.Trim();
        date = null;
        if (input.Length == 0) return true;
        if (!DateTime.TryParseExact(input, ["dd/MM/yyyy", "d/M/yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return false;

        date = parsed;
        return true;
    }

    public static List<ReceptionistAppointment> CheckedAppointments(DataGrid table) =>
        table.Items.Cast<ReceptionistAppointment>().Where(item => item.IsSelected).ToList();

    public static async Task ShowAppointmentAsync(UserControl page, ReceptionistShell shell,
        ReceptionistAppointment item, Func<Task> reload)
    {
        var dialog = Dialog(page, "Chi tiết lịch khám");
        var body = DialogBody(dialog, "Chi tiết lịch khám");
        Detail(body, "Mã lịch hẹn", item.Code);
        Detail(body, "Trạng thái", item.StatusLabel);
        Detail(body, "Bệnh nhân", $"{item.PatientName} ({item.PatientCode})");
        Detail(body, "Số điện thoại bệnh nhân", item.PatientPhone);
        Detail(body, "Bác sĩ", item.DoctorName);
        Detail(body, "Chuyên khoa", item.Specialty);
        Detail(body, "Ngày và giờ khám", $"{item.DateLabel} lúc {item.TimeLabel} (giờ Việt Nam)");
        Detail(body, "Lý do khám", item.Reason);
        if (!string.IsNullOrWhiteSpace(item.CancellationReason))
            Detail(body, "Lý do hủy", item.CancellationReason);

        bool? cancel = null;
        void SelectAction(bool shouldCancel)
        {
            cancel = shouldCancel;
            dialog.DialogResult = true;
        }

        if (item.CanConfirm)
            body.Children.Add(Button("Xác nhận lịch khám", () => SelectAction(false), primary: true));
        if (item.CanCancel)
            body.Children.Add(Button("Hủy lịch khám", () => SelectAction(true)));
        body.Children.Add(Button("Đóng", () => dialog.Close()));
        if (dialog.ShowDialog() == true && cancel is bool shouldCancel)
            await ChangeAppointmentsAsync(page, shell, [item], shouldCancel, reload);
    }

    public static async Task ChangeAppointmentsAsync(UserControl page, ReceptionistShell shell,
        IReadOnlyList<ReceptionistAppointment> items, bool cancel, Func<Task> reload)
    {
        if (items.Count is 0 or > ReceptionistService.MaxBatchSize)
        {
            shell.Notify($"Vui lòng chọn từ 1 đến {ReceptionistService.MaxBatchSize} lịch hẹn.", false);
            return;
        }

        var description = items.Count == 1
            ? $"{items[0].Code} · {items[0].PatientName} · {items[0].DateLabel} lúc {items[0].TimeLabel}"
            : $"{items.Count} lịch hẹn đã chọn";
        string? reason = null;
        if (cancel)
        {
            reason = AskCancellationReason(page, description);
            if (reason is null) return;
        }
        else if (items.Count > 1 && MessageBox.Show(Window.GetWindow(page),
            $"Xác nhận {description}?", "Xác nhận lịch khám", MessageBoxButton.OKCancel,
            MessageBoxImage.Question, MessageBoxResult.Cancel) != MessageBoxResult.OK)
        {
            return;
        }

        await shell.RunAsync(async () =>
        {
            var ids = items.Select(item => item.Id);
            if (cancel)
                await shell.Service.CancelAppointmentsAsync(ids, reason!);
            else
                await shell.Service.ConfirmAppointmentsAsync(ids);

            var action = cancel ? "hủy" : "xác nhận";
            var success = items.Count == 1 ? $"Đã {action} lịch hẹn {items[0].Code}."
                : $"Đã {action} {items.Count} lịch hẹn.";
            try
            {
                await reload();
                shell.Notify(success);
            }
            catch (Exception ex)
            {
                shell.Notify($"{success} Chưa tải lại được danh sách. {ReceptionistErrors.GetMessage(ex)}", false);
            }
        });
    }

    private static string? AskCancellationReason(UserControl page, string description)
    {
        var dialog = Dialog(page, "Xác nhận hủy lịch khám", 530);
        var body = DialogBody(dialog, "Xác nhận hủy lịch khám");
        Detail(body, "Lịch sẽ hủy", description);
        body.Children.Add(new TextBlock { Text = "Lý do hủy *", Margin = new Thickness(0, 18, 0, 8) });
        var reason = new TextBox
        {
            Style = (Style)page.FindResource("PatientInput"),
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 90,
            MaxLength = 1000
        };
        System.Windows.Automation.AutomationProperties.SetName(reason, "Lý do hủy");
        body.Children.Add(reason);

        var submit = Button("Xác nhận hủy", () => dialog.DialogResult = true, primary: true);
        submit.IsEnabled = false;
        reason.TextChanged += (_, _) => submit.IsEnabled = !string.IsNullOrWhiteSpace(reason.Text);
        body.Children.Add(submit);
        body.Children.Add(Button("Quay lại", () => dialog.Close()));
        dialog.Loaded += (_, _) => reason.Focus();
        return dialog.ShowDialog() == true ? reason.Text.Trim() : null;
    }

    public static Window Dialog(DependencyObject source, string title, double width = 650)
    {
        var window = new Window
        {
            Title = title,
            Width = width,
            SizeToContent = SizeToContent.Height,
            MaxHeight = Math.Max(400, SystemParameters.WorkArea.Height - 60),
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = Window.GetWindow(source),
            ResizeMode = ResizeMode.NoResize,
            Background = new SolidColorBrush(Color.FromRgb(246, 250, 255)),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 14
        };
        return window;
    }

    public static StackPanel DialogBody(Window dialog, string title)
    {
        var body = new StackPanel { Margin = new Thickness(28) };
        body.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 23,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(23, 51, 79)),
            Margin = new Thickness(0, 0, 0, 20),
            TextWrapping = TextWrapping.Wrap
        });
        dialog.Content = new ScrollViewer
        {
            Content = body,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        return body;
    }

    public static void Detail(Panel body, string label, string? value)
    {
        body.Children.Add(new TextBlock
        {
            Text = label,
            Foreground = Brushes.SlateGray,
            FontSize = 12,
            Margin = new Thickness(0, 10, 0, 5)
        });
        body.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(value) ? "Chưa có thông tin" : value,
            TextWrapping = TextWrapping.Wrap,
            Foreground = new SolidColorBrush(Color.FromRgb(23, 51, 79)),
            FontSize = 15
        });
    }

    public static Button Button(string label, Action action, bool primary = false)
    {
        var button = new Button
        {
            Content = label,
            Margin = new Thickness(0, 18, 0, 0),
            Padding = new Thickness(16, 10, 16, 10),
            Style = (Style)Application.Current.FindResource(primary ? "PrimaryButton" : "LinkButton")
        };
        button.Click += (_, _) => action();
        return button;
    }
}
