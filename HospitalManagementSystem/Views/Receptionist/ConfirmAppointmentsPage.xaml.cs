using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using HospitalManagementSystem.Models.Receptionist;

namespace HospitalManagementSystem.Views.Receptionist;

public partial class ConfirmAppointmentsPage : UserControl
{
    private readonly ReceptionistShell? _shell;
    private readonly DispatcherTimer _refreshTimer = new(DispatcherPriority.Background)
    {
        Interval = TimeSpan.FromSeconds(60)
    };
    private List<ReceptionistAppointment> _items = [];
    private bool _handlingAppointment;

    public ConfirmAppointmentsPage()
    {
        InitializeComponent();
    }

    public ConfirmAppointmentsPage(ReceptionistShell shell) : this()
    {
        _shell = shell;
        Loaded += (_, _) => _refreshTimer.Start();
        Unloaded += (_, _) => _refreshTimer.Stop();
        _refreshTimer.Tick += async (_, _) =>
        {
            if (IsVisible && !_handlingAppointment && !ConfirmSelectedButton.IsEnabled && !SearchInput.IsKeyboardFocusWithin)
                await shell.RunAsync(LoadAsync, showProgress: false);
        };
    }

    public async Task LoadAsync()
    {
        if (_shell is null) return;
        _items = await _shell.Service.GetAppointmentQueueAsync("pending");
        Filter();
    }

    private void Search_Changed(object sender, TextChangedEventArgs e)
    {
        if (PendingTable is not null) Filter();
    }

    private void Filter()
    {
        var search = SearchInput.Text.Trim();
        var rows = _items.Where(item => ReceptionistUi.MatchesAppointment(item, search)).ToList();
        foreach (var item in _items.Except(rows))
            item.IsSelected = false;

        PendingTable.ItemsSource = rows;
        UpdateSelection();
        EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Text = _items.Count == 0
            ? "Hiện không có lịch hẹn nào đang chờ xác nhận."
            : "Không tìm thấy lịch chờ xác nhận phù hợp với từ khóa.";
    }

    private void UpdateSelection()
    {
        var selected = ReceptionistUi.CheckedAppointments(PendingTable).Count;
        ConfirmSelectedButton.IsEnabled = selected > 0;
        SelectionText.Text = selected == 0 ? "" : $"Đã chọn {selected} lịch";
    }

    private void Selection_Click(object sender, RoutedEventArgs e) => UpdateSelection();

    private async void Detail_Click(object sender, RoutedEventArgs e)
    {
        if (_shell is null || ((FrameworkElement)sender).DataContext is not ReceptionistAppointment item) return;
        _handlingAppointment = true;
        try
        {
            await ReceptionistUi.ShowAppointmentAsync(this, _shell, item, LoadAsync);
        }
        finally
        {
            _handlingAppointment = false;
        }
    }

    private async void ConfirmSelected_Click(object sender, RoutedEventArgs e)
    {
        if (_shell is not null)
            await ReceptionistUi.ChangeAppointmentsAsync(this, _shell,
                ReceptionistUi.CheckedAppointments(PendingTable), cancel: false, LoadAsync);
    }
}
