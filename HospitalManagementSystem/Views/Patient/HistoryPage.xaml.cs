using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using HospitalManagementSystem.Models.Patient;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.Views.Patient;
public partial class HistoryPage : UserControl
{
    private readonly PatientShell _shell;
    private List<PatientMedicalRecord> _items=[];
    private bool _ready;
    public HistoryPage(PatientShell shell)
    {
        _shell=shell; InitializeComponent();
        PatientText.Text=$"{shell.Profile.FullName} · {shell.Profile.PatientCode}";
        HistoryText.Text="Tiền sử bệnh: "+(shell.Profile.MedicalHistory ?? "Chưa ghi nhận");
    }
    public async Task LoadAsync()
    {
        _items=await _shell.Service.GetRecordsAsync(); _ready=false;
        SpecialtyInput.ItemsSource=new[]{"Tất cả chuyên khoa"}.Concat(_items.Select(r=>r.Specialty).Distinct().Order());
        SpecialtyInput.SelectedIndex=0; _ready=true; Filter();
    }
    private void Filter_Changed(object sender,SelectionChangedEventArgs e) { if(_ready) Filter(); }
    private void DateFilter_Changed(object? sender,SelectionChangedEventArgs e) { if(_ready) Filter(); }
    private void Filter()
    {
        var from=FromDateInput.SelectedDate ?? DateTime.MinValue;
        var to=ToDateInput.SelectedDate ?? DateTime.MaxValue;
        if(from.Date>to.Date)
        {
            RecordsTable.ItemsSource=null;
            EmptyText.Text="Ngày kết thúc phải bằng hoặc sau ngày bắt đầu.";
            EmptyText.Visibility=Visibility.Visible;
            return;
        }
        var rows=PatientService.FilterRecordsByDateRange(_items,from,to)
            .Where(r=>SpecialtyInput.SelectedIndex<=0 || r.Specialty==(string?)SpecialtyInput.SelectedItem).ToList();
        RecordsTable.ItemsSource=rows; EmptyText.Visibility=rows.Count==0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Text="Không tìm thấy hồ sơ trong khoảng ngày đã chọn.";
    }
    private void Detail_Click(object sender,RoutedEventArgs e) { if(((FrameworkElement)sender).DataContext is PatientMedicalRecord item) ShowDetail(item); }
    private void Table_DoubleClick(object sender,MouseButtonEventArgs e)
    {
        if(e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(RecordsTable,source) is DataGridRow row
            && row.Item is PatientMedicalRecord item) ShowDetail(item);
    }
    private void ShowDetail(PatientMedicalRecord record)
    {
        var dialog=PatientUi.Dialog(this,"Chi tiết lịch sử khám bệnh",760); var body=PatientUi.DialogBody(dialog,"Chi tiết lịch sử khám bệnh");
        PatientUi.Detail(body,"Mã bệnh án",record.Code); PatientUi.Detail(body,"Ngày khám",record.DateLabel);
        PatientUi.Detail(body,"Bác sĩ",record.DoctorName); PatientUi.Detail(body,"Chuyên khoa",record.Specialty);
        PatientUi.Detail(body,"Chẩn đoán",record.Diagnosis); PatientUi.Detail(body,"Đơn thuốc / Hướng dẫn sử dụng",record.Prescription);
        PatientUi.Detail(body,"Ghi chú điều trị",record.TreatmentNotes);
        body.Children.Add(new TextBlock{Text="Để lưu PDF, chọn máy in Microsoft Print to PDF trong hộp thoại in.",
            TextWrapping=TextWrapping.Wrap,Foreground=System.Windows.Media.Brushes.SlateGray,FontSize=12,Margin=new Thickness(0,20,0,0)});
        body.Children.Add(PatientUi.Button("In / lưu PDF",()=>
        {
            try { PatientUi.PrintRecord(_shell.Profile,record); }
            catch(Exception) { MessageBox.Show(dialog,"Không thể in. Kiểm tra máy in hoặc Microsoft Print to PDF trên Windows.","In kết quả khám",MessageBoxButton.OK,MessageBoxImage.Warning); }
        },true));
        body.Children.Add(PatientUi.Button("Quay lại",()=>dialog.Close())); dialog.ShowDialog();
    }
}
