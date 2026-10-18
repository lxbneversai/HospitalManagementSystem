using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HospitalManagementSystem.Views.Receptionist;

internal static class ReceptionistUi
{
    public static Window Dialog(DependencyObject source, string title, double width = 650)
    {
        var window = new Window
        {
            Title = title,
            Width = width,
            SizeToContent = SizeToContent.Height,
            MaxHeight = Math.Max(400, SystemParameters.WorkArea.Height - 60),
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = Window.GetWindow(source),
            ResizeMode = ResizeMode.NoResize,
            Background = new SolidColorBrush(Color.FromRgb(246, 250, 255)),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 14
        };
        return window;
    }

    public static StackPanel DialogBody(Window dialog, string title)
    {
        var body = new StackPanel { Margin = new Thickness(28) };
        body.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 23,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(23, 51, 79)),
            Margin = new Thickness(0, 0, 0, 20),
            TextWrapping = TextWrapping.Wrap
        });
        dialog.Content = new ScrollViewer
        {
            Content = body,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        return body;
    }

    public static void Detail(Panel body, string label, string? value)
    {
        body.Children.Add(new TextBlock
        {
            Text = label,
            Foreground = Brushes.SlateGray,
            FontSize = 12,
            Margin = new Thickness(0, 10, 0, 5)
        });
        body.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(value) ? "Chưa có thông tin" : value,
            TextWrapping = TextWrapping.Wrap,
            Foreground = new SolidColorBrush(Color.FromRgb(23, 51, 79)),
            FontSize = 15
        });
    }

    public static Button Button(string label, Action action, bool primary = false)
    {
        var button = new Button
        {
            Content = label,
            Margin = new Thickness(0, 18, 0, 0),
            Padding = new Thickness(16, 10, 16, 10),
            Style = (Style)Application.Current.FindResource(primary ? "PrimaryButton" : "LinkButton")
        };
        button.Click += (_, _) => action();
        return button;
    }
}
