using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using HospitalManagementSystem.Models.Patient;

namespace HospitalManagementSystem.Views.Patient;
public partial class BookingPage : UserControl
{
    private readonly PatientShell _shell;
    private List<PatientDoctor> _doctors=[];
    private bool _initializing=true;
    private bool _filtering;
    public BookingPage(PatientShell shell)
    {
        _shell=shell; InitializeComponent();
        DateInput.DisplayDateStart=HospitalClock.Today; DateInput.DisplayDateEnd=HospitalClock.Today.AddDays(90);
    }
    public async Task LoadAsync()
    {
        _doctors=await _shell.Service.GetDoctorsAsync();
        SpecialtyInput.ItemsSource=new[]{"Tất cả chuyên khoa"}.Concat(_doctors.Select(d=>d.Specialty).Distinct().Order());
        SpecialtyInput.SelectedIndex=0; DateInput.SelectedDate=HospitalClock.Today;
        ApplyFilter(); _initializing=false;
    }
    private void Filter_Changed(object sender,SelectionChangedEventArgs e) { if(!_initializing) ApplyFilter(); }
    private void Search_Changed(object sender,TextChangedEventArgs e) { if(!_initializing) ApplyFilter(); }
    private void ApplyFilter()
    {
        _filtering=true;
        var old=(DoctorInput.SelectedItem as PatientDoctor)?.Id;
        var specialty=SpecialtyInput.SelectedItem as string;
        var search=SearchInput.Text.Trim();
        var filtered=_doctors.Where(d=>(SpecialtyInput.SelectedIndex<=0 || d.Specialty==specialty)
            && CultureInfo.GetCultureInfo("vi-VN").CompareInfo.IndexOf(d.FullName,search,CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)>=0).ToList();
        DoctorInput.ItemsSource=filtered; DoctorInput.SelectedItem=filtered.Find(d=>d.Id==old);
        DoctorMessage.Text=filtered.Count==0 ? "Không tìm thấy bác sĩ phù hợp." : $"Có {filtered.Count} bác sĩ. Vui lòng chọn bác sĩ muốn khám.";
        if(DoctorInput.SelectedItem is null) ClearSlots();
        _filtering=false;
    }
    private async void Doctor_Changed(object sender,SelectionChangedEventArgs e)
    { if(!_initializing && !_filtering) await _shell.RunAsync(LoadSlotsAsync); }
    private async void Date_Changed(object? sender,SelectionChangedEventArgs e)
    { if(!_initializing) await _shell.RunAsync(LoadSlotsAsync); }
    private void Date_Error(object? sender,DatePickerDateValidationErrorEventArgs e)
    { e.ThrowException=false; ClearSlots(); _shell.Notify("Ngày khám không hợp lệ. Vui lòng chọn trên lịch.",false); }
    private async void ReloadSlots_Click(object sender,RoutedEventArgs e) => await _shell.RunAsync(LoadSlotsAsync);
    private void Time_Changed(object sender,SelectionChangedEventArgs e) { if(BookButton!=null) BookButton.IsEnabled=TimeInput.SelectedItem is AvailableSlot; }
    private void ClearSlots()
    {
        TimeInput.ItemsSource=null; TimeInput.IsEnabled=false; BookButton.IsEnabled=false;
        SlotMessage.Text="Chọn bác sĩ và ngày khám để xem giờ trống.";
    }
    private async Task LoadSlotsAsync()
    {
        ClearSlots();
        if(DoctorInput.SelectedItem is not PatientDoctor doctor || DateInput.SelectedDate is not DateTime date) return;
        var slots=await _shell.Service.GetSlotsAsync(doctor.Id,date);
        TimeInput.ItemsSource=slots; TimeInput.IsEnabled=slots.Count>0;
        SlotMessage.Text=slots.Count>0 ? $"Có {slots.Count} khung giờ còn trống (giờ Việt Nam)." : "Không có giờ trống. Hãy chọn ngày hoặc bác sĩ khác.";
    }
    private async void Back_Click(object sender,RoutedEventArgs e) => await _shell.NavigateAsync("home");
    private async void Book_Click(object sender,RoutedEventArgs e)
    {
        if(DoctorInput.SelectedItem is not PatientDoctor doctor || DateInput.SelectedDate is not DateTime date
            || TimeInput.SelectedItem is not AvailableSlot slot) { _shell.Notify("Vui lòng chọn bác sĩ, ngày và giờ khám.",false); return; }
        var booked=false;
        await _shell.RunAsync(async()=>
        {
            ClearSlots(); SlotMessage.Text="Vui lòng tải lại khung giờ trước khi thử lại.";
            await _shell.Service.BookAsync(doctor.Id,date,slot.Time,ReasonInput.Text); booked=true;
        });
        if(booked) { await _shell.NavigateAsync("appointments"); _shell.Notify("Đặt lịch thành công. Lịch khám đang chờ lễ tân xác nhận."); }
    }
}
