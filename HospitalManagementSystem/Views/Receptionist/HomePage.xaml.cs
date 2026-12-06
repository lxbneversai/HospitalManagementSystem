using System.Windows;
using System.Windows.Controls;
using HospitalManagementSystem.Models.Receptionist;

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

    internal void ShowOverview(ReceptionistOverview overview)
    {
        OverviewPanel.DataContext = overview;
        OverviewPanel.Visibility = Visibility.Visible;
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
