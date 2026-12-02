using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HospitalManagementSystem.Views.Auth;

/// <summary>
/// Ô nhập mật khẩu tái sử dụng: chuyển giữa PasswordBox và TextBox khi nhấn Hiện/Ẩn.
/// </summary>
public partial class PasswordField : UserControl
{
    // Khóa đồng bộ để hai sự kiện thay đổi nội dung không gọi qua lại vô hạn.
    private bool _syncing;
    // DependencyProperty cho phép cấu hình lời gợi ý trực tiếp từ XAML và dùng trong binding.
    public static readonly DependencyProperty PlaceholderProperty = DependencyProperty.Register(
        nameof(Placeholder), typeof(string), typeof(PasswordField), new PropertyMetadata("Nhập mật khẩu"));

    public string Placeholder
    {
        get => (string)GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    // Lấy giá trị thống nhất từ PasswordBox, kể cả khi đang hiển thị bằng TextBox.
    public string Password
    {
        get => HiddenInput.Password;
        set => HiddenInput.Password = value;
    }

    public PasswordField() => InitializeComponent();
    public void FocusInput()
    {
        if (VisibleInput.Visibility == Visibility.Visible) VisibleInput.Focus();
        else HiddenInput.Focus();
    }

    // Xóa nội dung ở cả hai ô thông qua cơ chế đồng bộ, đồng thời trở lại chế độ che mật khẩu.
    public void Clear()
    {
        Password = "";
        SetVisibility(false);
    }

    // Sao chép nội dung từ ô che mật khẩu sang ô văn bản và cập nhật lời gợi ý khi rỗng.
    private void HiddenInput_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncing) return;
        _syncing = true;
        VisibleInput.Text = HiddenInput.Password;
        Watermark.Visibility = Password.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        _syncing = false;
    }

    // Chiều đồng bộ ngược lại khi người dùng sửa mật khẩu ở chế độ Hiện.
    private void VisibleInput_Changed(object sender, TextChangedEventArgs e)
    {
        if (_syncing) return;
        _syncing = true;
        HiddenInput.Password = VisibleInput.Text;
        Watermark.Visibility = Password.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        _syncing = false;
    }

    private void ToggleVisibility_Click(object sender, RoutedEventArgs e)
    {
        SetVisibility(VisibleInput.Visibility != Visibility.Visible);
        FocusInput();
        if (VisibleInput.Visibility == Visibility.Visible) VisibleInput.CaretIndex = VisibleInput.Text.Length;
    }

    // Chỉ đổi ô đang hiển thị; cập nhật cả nhãn hỗ trợ trình đọc màn hình.
    private void SetVisibility(bool visible)
    {
        HiddenInput.Visibility = visible ? Visibility.Collapsed : Visibility.Visible;
        VisibleInput.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        VisibilityIcon.Data = Geometry.Parse(visible
            ? "M 1,12 C 4,6 8,3 12,3 C 16,3 20,6 23,12 C 20,18 16,21 12,21 C 8,21 4,18 1,12 Z M 12,8 A 4,4 0 1 0 12,16 A 4,4 0 1 0 12,8 Z M 3,3 L 21,21"
            : "M 1,12 C 4,6 8,3 12,3 C 16,3 20,6 23,12 C 20,18 16,21 12,21 C 8,21 4,18 1,12 Z M 12,8 A 4,4 0 1 0 12,16 A 4,4 0 1 0 12,8 Z");
        VisibilityButton.ToolTip = visible ? "Ẩn mật khẩu" : "Hiện mật khẩu";
        System.Windows.Automation.AutomationProperties.SetName(VisibilityButton, visible ? "Ẩn mật khẩu" : "Hiện mật khẩu");
    }
}
