using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Controls.Primitives;
using HospitalManagementSystem.Models.Doctor;
using HospitalManagementSystem.Services;

namespace HospitalManagementSystem.Views.Doctor;

public partial class DoctorShell
{
    private UIElement BuildProfile()
    {
        var card = Card(); var body = new StackPanel(); card.Child = body;
        body.Children.Add(Section("Thông tin bác sĩ"));
        var identity = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
        identity.Children.Add(new Border { Width = 52, Height = 52, CornerRadius = new CornerRadius(26), Background = new SolidColorBrush(Color.FromRgb(229, 240, 252)), Child = new TextBlock { Text = "♙", FontSize = 30, Foreground = new SolidColorBrush(Color.FromRgb(123, 151, 183)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
        var name = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
        name.Children.Add(new TextBlock { Text = _profile!.FullName, FontSize = 17, FontWeight = FontWeights.SemiBold }); name.Children.Add(new TextBlock { Text = "Bác sĩ", Foreground = new SolidColorBrush(Color.FromRgb(103, 130, 162)), Margin = new Thickness(0, 3, 0, 0) }); identity.Children.Add(name); body.Children.Add(identity);
        var fields = new Grid(); fields.ColumnDefinitions.Add(new ColumnDefinition()); fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) }); fields.ColumnDefinitions.Add(new ColumnDefinition());
        for (var i = 0; i < 3; i++) fields.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        AddProfileField(fields, "Họ và tên", _profile.FullName, 0, 0); AddProfileField(fields, "Mã bác sĩ", _profile.DoctorCode, 0, 2);
        AddProfileField(fields, "Chuyên khoa", _profile.Specialty, 1, 0); AddProfileField(fields, "Số điện thoại", _profile.Phone, 1, 2);
        AddProfileField(fields, "Email", _profile.Email, 2, 0); AddProfileField(fields, "Lịch làm việc", _scheduleDisplay, 2, 2);
        body.Children.Add(fields);
        body.Children.Add(new Border { BorderBrush = new SolidColorBrush(Color.FromRgb(222, 234, 247)), BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(0, 18, 0, 0), Padding = new Thickness(0, 14, 0, 0), Child = new TextBlock { Text = "Thông tin bác sĩ được quản lý bởi quản trị viên.", Foreground = new SolidColorBrush(Color.FromRgb(103, 130, 162)), FontSize = 13 } });
        body.Children.Add(Button("Đổi mật khẩu", ChangePassword, true));
        return card;
    }

    private void ChangePassword()
    {
        var window = Dialog("Đổi mật khẩu", 520);
        var body = new StackPanel { Margin = new Thickness(26) }; window.Content = body;
        var current = PasswordField(body, "Mật khẩu hiện tại");
        var next = PasswordField(body, "Mật khẩu mới");
        var confirm = PasswordField(body, "Xác nhận mật khẩu mới");
        body.Children.Add(new TextBlock { Text = "Mật khẩu mới cần có ít nhất 8 ký tự.", Foreground = new SolidColorBrush(Color.FromRgb(103, 130, 162)), Margin = new Thickness(0, 2, 0, 12) });
        body.Children.Add(Button("Lưu mật khẩu mới", async () =>
        {
            try { await Service.ChangePasswordAsync(current.Password, next.Password, confirm.Password); window.Close(); Notify("Đã đổi mật khẩu thành công."); }
            catch (Exception ex) { Notify(DoctorService.GetMessage(ex), false); }
        }, true));
        window.ShowDialog();
    }

    private static PasswordBox PasswordField(Panel panel, string label)
    {
        panel.Children.Add(new TextBlock { Text = label, Foreground = new SolidColorBrush(Color.FromRgb(70, 98, 133)), Margin = new Thickness(0, 8, 0, 5) });
        var box = new PasswordBox { MinHeight = 44, Padding = new Thickness(12, 10, 12, 10), FontSize = 14, BorderBrush = new SolidColorBrush(Color.FromRgb(213, 227, 242)), BorderThickness = new Thickness(1) };
        panel.Children.Add(box); return box;
    }

}