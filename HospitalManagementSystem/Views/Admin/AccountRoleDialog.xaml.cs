using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using HospitalManagementSystem.Models.Admin;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.Views.Admin;

public partial class AccountRoleDialog : Window
{
    private readonly AdminService _service;
    private readonly AdminAccount _account;
    private bool _saving;
    private bool _loading;
    private bool _ready;
    private bool _closed;
    private int _loadVersion;
    private string? _loadedRole;
    private Guid? _ownProfileId;

    private sealed record ProfileChoice(Guid Id, string Label, Guid? UserId);
    private string SelectedRole => (Role.SelectedItem as ComboBoxItem)?.Tag as string ?? "";
    private Guid? SelectedPatientProfileId => _ownProfileId ?? (PatientProfile.SelectedItem as AdminPatientRoleProfile)?.Id;

    public AccountRoleDialog(AdminService service, AdminAccount account)
    {
        _service = service;
        _account = account;
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height - 40;
        AccountEmail.Text = account.Email;
        FullName.Text = account.FullName ?? "";
        _ready = true;
        Role.SelectedItem = Role.Items.OfType<ComboBoxItem>().FirstOrDefault(item => Equals(item.Tag, account.Role));
    }

    private async void Role_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_ready) await LoadProfilesAsync();
    }

    private async Task LoadProfilesAsync()
    {
        int version = ++_loadVersion;
        string role = SelectedRole;
        _loadedRole = null;
        _ownProfileId = null;
        StaffProfilePanel.Visibility = PatientProfilePanel.Visibility = LinkedProfileText.Visibility = Visibility.Collapsed;
        PatientProfile.ItemsSource = null;
        ErrorText.Visibility = Visibility.Collapsed;
        _loading = RequiresProfile(role);
        ReloadProfilesButton.Visibility = LoadingText.Visibility = _loading ? Visibility.Visible : Visibility.Collapsed;
        UpdateSaveButton();
        if (!_loading) return;
        try
        {
            if (role == "patient")
            {
                var patientProfiles = await _service.GetPatientRoleProfilesAsync(_account.Id);
                if (_closed || version != _loadVersion) return;
                _loadedRole = role;
                var linked = patientProfiles.FirstOrDefault(profile => profile.IsLinked);
                if (linked is not null)
                {
                    ShowLinkedProfile(linked.Id, linked.Label);
                }
                else
                {
                    bool hasChoices = patientProfiles.Count > 0;
                    PatientProfile.ItemsSource = patientProfiles;
                    PatientProfile.SelectedIndex = -1;
                    PatientProfile.Visibility = PatientProfileHint.Visibility = hasChoices ? Visibility.Visible : Visibility.Collapsed;
                    NoPatientProfileText.Visibility = hasChoices ? Visibility.Collapsed : Visibility.Visible;
                    PatientProfilePanel.Visibility = Visibility.Visible;
                }
                return;
            }
            List<ProfileChoice> profiles = role == "doctor"
                ? (await _service.GetDoctorsAsync()).Select(p => new ProfileChoice(p.Id, $"{p.DoctorCode} — {p.FullName} ({p.Email ?? "Chưa có email"})", p.UserId)).ToList()
                : (await _service.GetReceptionistsAsync()).Select(p => new ProfileChoice(p.Id, $"{p.EmployeeCode} — {p.FullName} ({p.Email ?? "Chưa có email"})", p.UserId)).ToList();
            if (_closed || version != _loadVersion) return;
            var owned = profiles.FirstOrDefault(profile => profile.UserId == _account.Id);
            _loadedRole = role;
            if (owned is not null)
            {
                ShowLinkedProfile(owned.Id, owned.Label);
            }
            else
            {
                var available = profiles.Where(profile => profile.UserId is null).ToList();
                ExistingProfile.ItemsSource = available;
                ExistingProfile.SelectedIndex = -1;
                ProfileMode.SelectedIndex = available.Count == 0 ? 1 : 0;
                StaffProfilePanel.Visibility = Visibility.Visible;
            }
            CodeLabel.Text = role == "doctor" ? "Mã bác sĩ" : "Mã lễ tân";
            SpecialtyPanel.Visibility = role == "doctor" ? Visibility.Visible : Visibility.Collapsed;
            ShiftPanel.Visibility = role == "receptionist" ? Visibility.Visible : Visibility.Collapsed;
            UpdateProfileMode();
        }
        catch (Exception ex)
        {
            if (!_closed && version == _loadVersion) ShowError(AdminService.GetMessage(ex));
        }
        finally
        {
            if (!_closed && version == _loadVersion)
            {
                _loading = false;
                LoadingText.Visibility = Visibility.Collapsed;
                UpdateSaveButton();
            }
        }
    }

    private static bool RequiresProfile(string role) => role is "patient" or "doctor" or "receptionist";

    private void ShowLinkedProfile(Guid id, string label)
    {
        _ownProfileId = id;
        LinkedProfileText.Text = "Hồ sơ đã liên kết\n" + label;
        LinkedProfileText.Visibility = Visibility.Visible;
    }

    private void UpdateSaveButton()
    {
        string role = SelectedRole;
        SaveButton.IsEnabled = !_loading && !_saving && role.Length > 0
            && (!RequiresProfile(role) || _loadedRole == role)
            && (role != "patient" || SelectedPatientProfileId.HasValue);
    }

    private void PatientProfile_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_ready) UpdateSaveButton();
    }

    private void ProfileMode_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_ready) UpdateProfileMode();
    }

    private void UpdateProfileMode()
    {
        bool create = ProfileMode.SelectedIndex == 1;
        NewProfilePanel.Visibility = create ? Visibility.Visible : Visibility.Collapsed;
        ExistingProfilePanel.Visibility = create ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void ReloadProfiles_Click(object sender, RoutedEventArgs e) => await LoadProfilesAsync();

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_saving || _loading) return;
        string role = SelectedRole;
        if (string.IsNullOrEmpty(role)) { ShowError("Vui lòng chọn vai trò."); return; }
        bool staff = role is "doctor" or "receptionist";
        if (RequiresProfile(role) && _loadedRole != role) { ShowError("Vui lòng tải lại hồ sơ trước khi lưu."); return; }
        Guid? patientProfileId = role == "patient" ? SelectedPatientProfileId : null;
        if (role == "patient" && !patientProfileId.HasValue)
        {
            ShowError("Vui lòng chọn hồ sơ bệnh nhân chưa liên kết.");
            return;
        }
        if (staff && _ownProfileId is null && ProfileMode.SelectedIndex == 0 && ExistingProfile.SelectedItem is not ProfileChoice)
        {
            ShowError("Chọn hồ sơ có sẵn hoặc chọn Tạo hồ sơ mới.");
            return;
        }
        _saving = true;
        Form.IsEnabled = CancelButton.IsEnabled = SaveButton.IsEnabled = false;
        SaveButton.Content = "Đang lưu...";
        ErrorText.Visibility = Visibility.Collapsed;
        try
        {
            if (patientProfileId is Guid profileId)
            {
                await _service.AssignPatientRoleAsync(_account.Id, profileId);
            }
            else if (staff)
            {
                await _service.AssignStaffRoleAsync(new StaffRoleAssignment
                {
                    AccountId = _account.Id, Role = role,
                    ProfileId = _ownProfileId ?? (ProfileMode.SelectedIndex == 0 ? (ExistingProfile.SelectedItem as ProfileChoice)?.Id : null),
                    FullName = FullName.Text, Phone = Phone.Text,
                    Specialty = Specialty.Text, WorkShift = WorkShift.Text
                });
            }
            else await _service.SetAccountRoleAsync(_account.Id, role);
            _saving = false;
            DialogResult = true;
        }
        catch (Exception ex) { ShowError(AdminService.GetMessage(ex)); }
        finally
        {
            _saving = false;
            Form.IsEnabled = CancelButton.IsEnabled = true;
            UpdateSaveButton();
            SaveButton.Content = "Lưu quyền";
        }
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
    private void Window_Closing(object? sender, CancelEventArgs e) => e.Cancel = _saving;
    private void Window_Closed(object? sender, EventArgs e) { _closed = true; _loadVersion++; }
}
