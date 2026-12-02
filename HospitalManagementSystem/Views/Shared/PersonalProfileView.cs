using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using HospitalManagementSystem.Services;
using HospitalManagementSystem.Views.Auth;

namespace HospitalManagementSystem.Views.Shared;

internal static class PersonalProfileView
{
    public static UIElement Build(string heading, IEnumerable<(string Label, string? Value)> details,
        Action<string, bool> notify)
    {
        var body = new StackPanel();
        body.Children.Add(new TextBlock { Text = heading, Style = (Style)Application.Current.FindResource("WorkspaceSection") });
        var grid = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var fields = details.ToList();
        for (var i = 0; i < (fields.Count + 1) / 2; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var i = 0; i < fields.Count; i++)
        {
            var (label, value) = fields[i];
            var column = i % 2 == 0 ? 0 : 2;
            var row = i / 2;
            var field = new StackPanel { Margin = new Thickness(0, 0, 0, 13) };
            field.Children.Add(new TextBlock { Text = label, FontSize = 12, FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(82, 111, 148)), Margin = new Thickness(0, 0, 0, 6) });
            field.Children.Add(new Border { Background = new SolidColorBrush(Color.FromRgb(247, 250, 254)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(216, 230, 246)), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7), Padding = new Thickness(12),
                Child = new TextBlock { Text = string.IsNullOrWhiteSpace(value) ? "—" : value,
                    Foreground = new SolidColorBrush(Color.FromRgb(45, 69, 99)), TextWrapping = TextWrapping.Wrap } });
            Grid.SetRow(field, row); Grid.SetColumn(field, column); grid.Children.Add(field);
        }
        body.Children.Add(grid);
        body.Children.Add(new TextBlock { Text = "Thông tin hồ sơ do quản trị viên quản lý. Bạn có thể tự đổi mật khẩu đăng nhập.",
            Foreground = new SolidColorBrush(Color.FromRgb(103, 130, 162)), FontSize = 13,
            Margin = new Thickness(0, 4, 0, 14), TextWrapping = TextWrapping.Wrap });
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var change = new Button { Content = "Đổi mật khẩu", Style = (Style)Application.Current.FindResource("PrimaryButton"),
            Padding = new Thickness(18, 10, 18, 10), MinHeight = 43, FontSize = 14 };
        change.Click += (_, _) => ChangePassword(notify);
        actions.Children.Add(change); body.Children.Add(actions);
        return new Border { Style = (Style)Application.Current.FindResource("WorkspaceCard"), Child = body };
    }

    private static void ChangePassword(Action<string, bool> notify)
    {
        var dialog = new Window { Title = "Đổi mật khẩu", Width = 500, SizeToContent = SizeToContent.Height,
            MaxHeight = SystemParameters.WorkArea.Height - 60, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = Application.Current.MainWindow, ResizeMode = ResizeMode.CanResize, Background = Brushes.White,
            FontFamily = new FontFamily("Segoe UI"), FontSize = 14 };
        var body = new StackPanel { Margin = new Thickness(24) };
        dialog.Content = body;
        var current = AddPassword(body, "Mật khẩu hiện tại");
        var next = AddPassword(body, "Mật khẩu mới (tối thiểu 8 ký tự)");
        var confirm = AddPassword(body, "Xác nhận mật khẩu mới");
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Firebrick, Margin = new Thickness(0, 12, 0, 0) };
        body.Children.Add(error);
        var save = new Button { Content = "Lưu mật khẩu mới", Style = (Style)Application.Current.FindResource("PrimaryButton"),
            Padding = new Thickness(16, 9, 16, 9), Margin = new Thickness(0, 14, 0, 0), MinHeight = 42 };
        save.Click += async (_, _) =>
        {
            save.IsEnabled = false; error.Text = "";
            try
            {
                await PersonalAccountService.ChangePasswordAsync(current.Password, next.Password, confirm.Password);
                current.Clear(); next.Clear(); confirm.Clear(); dialog.Close(); notify("Đổi mật khẩu thành công.", true);
            }
            catch (Exception ex) { error.Text = ex is ArgumentException or InvalidOperationException ? ex.Message : AuthenticationService.GetErrorMessage(ex); }
            finally { save.IsEnabled = true; }
        };
        body.Children.Add(save);
        dialog.Closed += (_, _) => { current.Clear(); next.Clear(); confirm.Clear(); };
        dialog.ShowDialog();
    }

    private static PasswordField AddPassword(Panel panel, string label)
    {
        panel.Children.Add(new TextBlock { Text = label, Foreground = new SolidColorBrush(Color.FromRgb(70, 98, 133)), Margin = new Thickness(0, 8, 0, 5) });
        var input = new PasswordField { Placeholder = "Nhập " + label.ToLowerInvariant() };
        panel.Children.Add(input); return input;
    }
}
