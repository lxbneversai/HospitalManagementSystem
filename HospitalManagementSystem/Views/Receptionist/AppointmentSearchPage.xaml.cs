using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using HospitalManagementSystem.Models.Receptionist;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.Views.Receptionist;

public partial class AppointmentSearchPage : UserControl
{
    private readonly ReceptionistShell _shell;
    private SearchFilters _filters = new("", "", "", null, null);
    private int _offset;

    private sealed record SearchFilters(string Query, string Doctor, string Status, DateTime? From, DateTime? To);

    private static readonly Dictionary<string, string> Statuses = new()
    {
        [""] = "Tất cả trạng thái",
        ["pending"] = "Chờ xác nhận",
        ["confirmed"] = "Đã xác nhận",
        ["cancelled"] = "Đã hủy",
        ["completed"] = "Đã khám",
        ["rejected"] = "Từ chối"
    };

    public AppointmentSearchPage(ReceptionistShell shell)
    {
        _shell = shell;
        InitializeComponent();
        StatusInput.ItemsSource = Statuses;
        StatusInput.DisplayMemberPath = "Value";
        StatusInput.SelectedValuePath = "Key";
        StatusInput.SelectedIndex = 0;
    }

    public Task LoadAsync() => LoadPageAsync(_filters, _offset);

    private async Task LoadPageAsync(SearchFilters filters, int offset)
    {
        const int pageSize = ReceptionistService.PageSize;
        var rows = await _shell.Service.GetAppointmentPageAsync(filters.Query, filters.Doctor, filters.Status,
            filters.From, filters.To, offset);
        if (rows.Count == 0 && offset >= pageSize)
        {
            await LoadPageAsync(filters, offset - pageSize);
            return;
        }

        _filters = filters;
        _offset = offset;
        AppointmentsTable.ItemsSource = rows.Take(pageSize).ToList();
        EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        PreviousButton.IsEnabled = offset > 0;
        NextButton.IsEnabled = rows.Count > pageSize;
        PageText.Text = $"Trang {offset / pageSize + 1}";
    }

    private async void Search_Click(object sender, RoutedEventArgs e)
    {
        if (!ReceptionistUi.TryReadDate(FromInput.Text, out var from))
        {
            FilterError.Text = "Ngày bắt đầu không hợp lệ. Vui lòng nhập theo dạng dd/MM/yyyy.";
            FromInput.Focus();
            return;
        }
        if (!ReceptionistUi.TryReadDate(ToInput.Text, out var to))
        {
            FilterError.Text = "Ngày kết thúc không hợp lệ. Vui lòng nhập theo dạng dd/MM/yyyy.";
            ToInput.Focus();
            return;
        }
        if (from > to)
        {
            FilterError.Text = "Ngày kết thúc phải từ ngày bắt đầu trở đi.";
            ToInput.Focus();
            return;
        }

        FilterError.Text = "";
        var filters = new SearchFilters(QueryInput.Text.Trim(), DoctorInput.Text.Trim(),
            StatusInput.SelectedValue as string ?? "", from, to);
        await _shell.RunAsync(() => LoadPageAsync(filters, 0));
    }

    private async void Previous_Click(object sender, RoutedEventArgs e) =>
        await _shell.RunAsync(() => LoadPageAsync(_filters, _offset - ReceptionistService.PageSize));

    private async void Next_Click(object sender, RoutedEventArgs e) =>
        await _shell.RunAsync(() => LoadPageAsync(_filters, _offset + ReceptionistService.PageSize));

    private async void Detail_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is ReceptionistAppointment item)
            await ReceptionistUi.ShowAppointmentAsync(this, _shell, item, LoadAsync);
    }
}
