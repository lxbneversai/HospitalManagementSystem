using System.Windows;
using System.Windows.Controls;
namespace HospitalManagementSystem.Views.Patient;
public partial class HomePage : UserControl
{
    private readonly PatientShell _shell;
    public HomePage(PatientShell shell)
    {
        _shell=shell; InitializeComponent(); WelcomeText.Text=$"Chào mừng, {shell.Profile.FullName}!";
        // Giữ bốn thẻ cùng hàng và co tỷ lệ trên cửa sổ nhỏ; cửa sổ rộng vẫn lấp đầy vùng nội dung.
        SizeChanged+=(_,e)=>HomeContent.Width=Math.Max(1032,e.NewSize.Width);
    }
    private async void Open_Click(object sender,RoutedEventArgs e) => await _shell.NavigateAsync((string)((Button)sender).Tag);
}
