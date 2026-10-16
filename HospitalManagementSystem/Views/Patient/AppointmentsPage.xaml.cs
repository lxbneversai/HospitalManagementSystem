using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using HospitalManagementSystem.Models.Patient;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.Views.Patient;
public partial class AppointmentsPage : UserControl
{
    private readonly PatientShell _shell;
    private List<PatientAppointment> _items=[];
    private bool _ready;
    private static readonly Dictionary<string,string> Statuses=new()
    { [""]="Tất cả trạng thái",["pending"]="Chờ xác nhận",["confirmed"]="Đã xác nhận",["cancelled"]="Đã hủy",["completed"]="Đã khám",["rejected"]="Từ chối" };
    public AppointmentsPage(PatientShell shell)
    {
        _shell=shell; InitializeComponent(); StatusInput.ItemsSource=Statuses;
        StatusInput.DisplayMemberPath="Value"; StatusInput.SelectedValuePath="Key"; StatusInput.SelectedIndex=0; _ready=true;
    }
    public async Task LoadAsync() { _items=await _shell.Service.GetAppointmentsAsync(); Filter(); }
    private void Search_Changed(object sender,TextChangedEventArgs e) { if(_ready) Filter(); }
    private void Status_Changed(object sender,SelectionChangedEventArgs e) { if(_ready) Filter(); }
    private void Filter()
    {
        var status=StatusInput.SelectedValue as string ?? ""; var search=SearchInput.Text.Trim();
        var rows=_items.Where(a=>(status=="" || a.Status==status || (status=="cancelled" && a.Status=="canceled"))
            && (a.Code.Contains(search,StringComparison.OrdinalIgnoreCase) || a.Id.ToString().Contains(search,StringComparison.OrdinalIgnoreCase)
            || a.DoctorName.Contains(search,StringComparison.CurrentCultureIgnoreCase))).ToList();
        AppointmentsTable.ItemsSource=rows; EmptyText.Visibility=rows.Count==0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Text=_items.Count==0 ? "Bạn chưa có lịch khám nào. Chọn Đặt lịch khám để bắt đầu." : "Không tìm thấy lịch khám phù hợp.";
    }
    private void Detail_Click(object sender,RoutedEventArgs e) { if(((FrameworkElement)sender).DataContext is PatientAppointment item) ShowDetail(item); }
    private void Table_DoubleClick(object sender,MouseButtonEventArgs e)
    {
        if(e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(AppointmentsTable,source) is DataGridRow row
            && row.Item is PatientAppointment item) ShowDetail(item);
    }
    private void ShowDetail(PatientAppointment item)
    {
        var dialog=PatientUi.Dialog(this,"Chi tiết lịch khám"); var body=PatientUi.DialogBody(dialog,"Chi tiết lịch khám");
        PatientUi.Detail(body,"Mã lịch hẹn",item.Code); PatientUi.Detail(body,"Trạng thái",item.StatusLabel);
        PatientUi.Detail(body,"Bác sĩ",item.DoctorName); PatientUi.Detail(body,"Chuyên khoa",item.Specialty);
        PatientUi.Detail(body,"Ngày và giờ khám",$"{item.DateLabel} lúc {item.TimeLabel} (giờ Việt Nam)");
        PatientUi.Detail(body,"Lý do khám",item.Reason);
        if(!string.IsNullOrEmpty(item.CancellationReason)) PatientUi.Detail(body,"Lý do hủy",item.CancellationReason);
        body.Children.Add(PatientUi.Button("Quay lại",()=>dialog.Close()));
        if(item.CanCancel) body.Children.Add(PatientUi.Button("Hủy lịch khám",async()=>{dialog.Close();await CancelAsync(item);}));
        dialog.ShowDialog();
    }
    private async Task CancelAsync(PatientAppointment item)
    {
        var dialog=PatientUi.Dialog(this,"Xác nhận hủy lịch khám",530); var body=PatientUi.DialogBody(dialog,"Xác nhận hủy lịch khám");
        PatientUi.Detail(body,"Lịch sẽ hủy",$"{item.DoctorName} — {item.DateLabel} {item.TimeLabel}");
        body.Children.Add(new TextBlock{Text="Lý do hủy",Margin=new Thickness(0,18,0,8)});
        var reason=new TextBox{Style=(Style)FindResource("PatientInput"),AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=90,MaxLength=1000};
        body.Children.Add(reason);
        var error=new TextBlock{Foreground=System.Windows.Media.Brushes.Firebrick,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,0)};
        body.Children.Add(error); var saving=false;
        var submit=PatientUi.Button("Xác nhận hủy",()=>{},true);
        submit.Click+=async(_,_)=>
        {
            if(saving)return; saving=true; body.IsEnabled=false; error.Text="";
            try { await _shell.Service.CancelAsync(item.Id,reason.Text); saving=false; dialog.DialogResult=true; }
            catch(Exception ex) { error.Text=PatientErrors.GetMessage(ex); }
            finally { saving=false; body.IsEnabled=true; }
        };
        body.Children.Add(submit); body.Children.Add(PatientUi.Button("Giữ lịch khám",()=>dialog.Close()));
        dialog.Closing+=(_,args)=>{if(saving)args.Cancel=true;};
        if(dialog.ShowDialog()==true) await _shell.RunAsync(async()=>{await LoadAsync();_shell.Notify("Đã hủy lịch khám.");});
    }
}
