using System.Windows;
using System.Windows.Controls;

namespace HospitalManagementSystem.Views.Receptionist;

public partial class HomePage : UserControl
{
    private readonly ReceptionistShell? _shell;

    public HomePage()
    {
        InitializeComponent();
    }

    public HomePage(ReceptionistShell shell) : this()
    {
        _shell = shell;

        var fullName = shell.Profile?.FullName;
        WelcomeText.Text = string.IsNullOrWhiteSpace(fullName)
            ? "Chào mừng, nhân viên lễ tân!"
            : $"Chào mừng, {fullName}!";
    }

    private async void Card_Click(object sender, RoutedEventArgs e)
    {
        if (_shell is null) return;
        if (sender is Button { Tag: string route } && !string.IsNullOrWhiteSpace(route))
        {
            await _shell.NavigateAsync(route);
        }
    }
}