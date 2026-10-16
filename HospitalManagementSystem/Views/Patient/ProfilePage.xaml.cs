using System.Windows;
using System.Windows.Controls;
using HospitalManagementSystem.Services;
using HospitalManagementSystem.Views.Auth;

namespace HospitalManagementSystem.Views.Patient;
public partial class ProfilePage : UserControl
{
    private readonly PatientShell _shell;
    private bool _editing;
    public ProfilePage(PatientShell shell) { _shell=shell; InitializeComponent(); Fill(); }
    private void Fill()
    {
        var p=_shell.Profile;
        NameInput.Text=p.FullName; CodeInput.Text=p.PatientCode ?? "Chưa cấp mã";
        CodeInput.ToolTip=CodeInput.Text; BirthInput.Text=p.DateOfBirth.ToString("dd/MM/yyyy");
        GenderInput.Text=p.Gender; PhoneInput.Text=p.Phone; EmailInput.Text=p.Email ?? "";
        AddressInput.Text=p.Address ?? ""; HistoryInput.Text=p.MedicalHistory ?? "Chưa ghi nhận";
    }
    private void SetEditing(bool editing)
    {
        _editing=editing; PhoneInput.IsReadOnly=EmailInput.IsReadOnly=AddressInput.IsReadOnly=!editing;
        CancelButton.Visibility=editing ? Visibility.Visible : Visibility.Collapsed;
        EditButton.Content=editing ? "Lưu thay đổi" : "Chỉnh sửa thông tin";
        ChangePasswordButton.IsEnabled=!editing;
        if(editing) PhoneInput.Focus();
    }
    private async void Edit_Click(object sender,RoutedEventArgs e)
    {
        if(!_editing) { SetEditing(true); return; }
        await _shell.RunAsync(async()=>
        {
            _shell.SetProfile(await _shell.Service.UpdateProfileAsync(PhoneInput.Text,EmailInput.Text,AddressInput.Text));
            Fill(); SetEditing(false); _shell.Notify("Đã lưu thông tin liên hệ.");
        });
    }
    private void Cancel_Click(object sender,RoutedEventArgs e) { Fill(); SetEditing(false); }
    private void Password_Click(object sender,RoutedEventArgs e)
    {
        var dialog=PatientUi.Dialog(this,"Đổi mật khẩu",510);
        var body=PatientUi.DialogBody(dialog,"Đổi mật khẩu");
        var current=new PasswordField(); var next=new PasswordField(); var confirm=new PasswordField();
        foreach(var (title,input) in new[]{("Mật khẩu hiện tại",current),("Mật khẩu mới (tối thiểu 8 ký tự)",next),("Xác nhận mật khẩu mới",confirm)})
        { body.Children.Add(new TextBlock{Text=title,Margin=new Thickness(0,12,0,8)}); body.Children.Add(input); }
        var error=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=System.Windows.Media.Brushes.Firebrick,Margin=new Thickness(0,14,0,0)};
        body.Children.Add(error);
        var saving=false;
        var save=PatientUi.Button("Xác nhận",()=>{},true);
        save.Click+=async (_,_)=>
        {
            if(saving) return; saving=true; body.IsEnabled=false; error.Text="";
            try
            {
                await _shell.Service.ChangePasswordAsync(current.Password,next.Password,confirm.Password);
                current.Clear(); next.Clear(); confirm.Clear(); saving=false; dialog.DialogResult=true;
                _shell.Notify("Đổi mật khẩu thành công.");
            }
            catch(Exception ex) { error.Text=PatientErrors.GetMessage(ex); }
            finally { saving=false; body.IsEnabled=true; }
        };
        body.Children.Add(save); body.Children.Add(PatientUi.Button("Quay lại",()=>dialog.Close()));
        dialog.Closing+=(_,args)=>{if(saving)args.Cancel=true;};
        dialog.Closed+=(_,_)=>{current.Clear();next.Clear();confirm.Clear();};
        dialog.ShowDialog();
    }
}
