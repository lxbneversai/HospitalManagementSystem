using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using HospitalManagementSystem.Models.Receptionist;

namespace HospitalManagementSystem.Views.Receptionist;

public partial class CancelAppointmentsPage : UserControl
{
    private readonly ReceptionistShell? _shell;
    private List<ReceptionistAppointment> _items = [];
    private bool _ready;

    public CancelAppointmentsPage()
    {
        InitializeComponent();
        _ready = true;
    }

    public CancelAppointmentsPage(ReceptionistShell shell) : this()
    {
        _shell = shell;
    }

    public async Task LoadAsync()
    {
        if (_shell is null) return;
        _items = await _shell.Service.GetAppointmentQueueAsync("cancellable");
        Filter();
    }

    private void Search_Changed(object sender, TextChangedEventArgs e)
    {
        if (_ready) Filter();
    }

    private void Filter()
    {
        var search = SearchInput.Text.Trim();
        var doctor = DoctorInput.Text.Trim();
        var validDate = ReceptionistUi.TryReadDate(DateInput.Text, out var date);
        var rows = _items.Where(item => validDate && ReceptionistUi.MatchesAppointment(item, search) &&
            (doctor.Length == 0 || ReceptionistUi.Contains(item.DoctorName, doctor)) &&
            (date is null || item.Date.Date == date.Value.Date)).ToList();
        foreach (var item in _items.Except(rows))
            item.IsSelected = false;

        CancellableTable.ItemsSource = rows;
        UpdateSelection();
        EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Text = !validDate ? "Ngày khám không hợp lệ. Vui lòng nhập theo dạng dd/MM/yyyy." : _items.Count == 0
            ? "Hiện không có lịch khám nào có thể hủy."
            : "Không tìm thấy lịch khám phù hợp với bộ lọc.";
    }

    private void UpdateSelection()
    {
        var selected = ReceptionistUi.CheckedAppointments(CancellableTable).Count;
        CancelSelectedButton.IsEnabled = selected > 0;
        SelectionText.Text = selected == 0 ? "" : $"Đã chọn {selected} lịch";
    }

    private void Selection_Click(object sender, RoutedEventArgs e) => UpdateSelection();

    private async void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (_shell is not null && ((FrameworkElement)sender).DataContext is ReceptionistAppointment item)
            await ReceptionistUi.ChangeAppointmentsAsync(this, _shell, [item], cancel: true, LoadAsync);
    }

    private async void CancelSelected_Click(object sender, RoutedEventArgs e)
    {
        if (_shell is not null)
            await ReceptionistUi.ChangeAppointmentsAsync(this, _shell,
                ReceptionistUi.CheckedAppointments(CancellableTable), cancel: true, LoadAsync);
    }
}
