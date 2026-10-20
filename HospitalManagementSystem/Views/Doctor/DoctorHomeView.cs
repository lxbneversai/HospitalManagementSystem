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

    private UIElement BuildHome()
    {
        var root = new StackPanel { Width = 1032 };
        var welcome = new Border
        {
            Height = 178, CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 0, 0, 18), ClipToBounds = true,
            Background = new LinearGradientBrush(Color.FromRgb(223, 240, 255), Color.FromRgb(230, 244, 255), 90)
        };
        var hero = new Grid();
        hero.ColumnDefinitions.Add(new ColumnDefinition());
        hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(365) });
        var artwork = new Image
        {
            Source = (ImageSource)FindResource("PatientHospitalArtwork"), Width = 365, Height = 162,
            VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Right,
            OpacityMask = new LinearGradientBrush(new GradientStopCollection
            {
                new GradientStop(Colors.Transparent, 0), new GradientStop(Colors.White, 0.12), new GradientStop(Colors.White, 1)
            }, new Point(0, 0), new Point(1, 0))
        };
        Grid.SetColumn(artwork, 1); hero.Children.Add(artwork);
        var greeting = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(28, 0, 28, 0) };
        greeting.Children.Add(new TextBlock
        {
            Text = $"Chào mừng, BS. {_profile!.FullName}!", FontSize = 38, FontWeight = FontWeights.Bold,
            Foreground = (Brush)FindResource("WorkspaceInkBrush"), TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 0, 325, 0), ToolTip = $"Chào mừng, BS. {_profile.FullName}!"
        });
        greeting.Children.Add(new TextBlock
        {
            Text = "Chúc bác sĩ một ngày làm việc hiệu quả!", FontSize = 24,
            Foreground = new SolidColorBrush(Color.FromRgb(107, 130, 157)),
            Margin = new Thickness(0, 10, 270, 0), TextTrimming = TextTrimming.CharacterEllipsis
        });
        Grid.SetColumnSpan(greeting, 2); hero.Children.Add(greeting); welcome.Child = hero; root.Children.Add(welcome);
        var cards = new[]
        {
            ("profile", "Thông tin cá nhân", "Xem hồ sơ và thông tin bác sĩ", Color.FromRgb(225, 239, 255), Color.FromRgb(24, 119, 230)),
            ("appointments", "Lịch khám", "Xem danh sách lịch khám được phân công", Color.FromRgb(225, 248, 237), Color.FromRgb(24, 173, 112)),
            ("patients", "Quản lý bệnh nhân", "Xem và cập nhật thông tin bệnh nhân", Color.FromRgb(242, 231, 255), Color.FromRgb(137, 65, 220)),
            ("create", "Tạo hồ sơ bệnh án", "Tạo hồ sơ bệnh án sau khi khám", Color.FromRgb(255, 240, 222), Color.FromRgb(237, 144, 28)),
            ("update", "Cập nhật hồ sơ bệnh án", "Cập nhật thông tin hồ sơ bệnh án", Color.FromRgb(225, 239, 255), Color.FromRgb(24, 119, 230)),
            ("records", "Tra cứu hồ sơ bệnh án", "Tìm kiếm và xem lịch sử khám chữa bệnh", Color.FromRgb(225, 248, 237), Color.FromRgb(24, 173, 112))
        };
        var grid = new UniformGrid { Columns = 3, Margin = new Thickness(-7, -7, -7, 0) };
        foreach (var (route, title, description, iconBackground, iconForeground) in cards)
        {
            var text = new StackPanel();
            text.Children.Add(new Border
            {
                Background = new SolidColorBrush(iconBackground), CornerRadius = new CornerRadius(15),
                Width = 72, Height = 72, HorizontalAlignment = HorizontalAlignment.Left,
                Child = BuildCardIcon(route, new SolidColorBrush(iconForeground))
            });
            text.Children.Add(new TextBlock
            {
                Text = title, FontSize = 18, FontWeight = FontWeights.Bold,
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 14, 0, 7)
            });
            text.Children.Add(new TextBlock
            {
                Text = description, FontSize = 15, LineHeight = 21,
                Foreground = new SolidColorBrush(Color.FromRgb(96, 115, 147)),
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 17, 0)
            });
            var content = new Grid(); content.Children.Add(text);
            content.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 1,1 L 7,7 1,13"), Stroke = new SolidColorBrush(Color.FromRgb(84, 104, 135)),
                StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 135, 0, 0)
            });
            var button = new Button
            {
                Content = content, Tag = route, ToolTip = title, Margin = new Thickness(7),
                Style = (Style)FindResource("WorkspaceHomeCard")
            };
            button.Click += async (_, _) => await NavigateAsync(route); grid.Children.Add(button);
        }
        root.Children.Add(grid);
        return new Viewbox { Child = root, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, VerticalAlignment = VerticalAlignment.Top };
    }

    private static UIElement BuildCardIcon(string route, Brush brush)
    {
        var data = route switch
        {
            "profile" => "M16,6 A4,4 0 1 1 8,6 A4,4 0 1 1 16,6 M4,22 V20 C4,13 20,13 20,20 V22 Z",
            "appointments" => "M5,5 L19,5 L19,20 L5,20 Z M8,3 L8,7 M16,3 L16,7 M5,9 L19,9 M8,12 L10,12 M13,12 L16,12 M8,15 L10,15",
            "patients" => "M10,11 A3,3 0 1 0 10,5 A3,3 0 1 0 10,11 M17,12 A2.5,2.5 0 1 0 17,7 M3,20 C3,15 6,13 10,13 C14,13 17,15 17,20 Z M15,14 C18,14 21,16 21,20",
            "create" => "M6,3 L15,3 L19,7 L19,21 L6,21 Z M15,3 L15,7 L19,7 M9,13 L16,13 M12.5,9.5 L12.5,16.5",
            "update" => "M3,7 L10,7 L12,9 L21,9 L21,19 L3,19 Z M3,7 L3,5 L10,5 L12,7",
            _ => "M5,3 L15,3 L19,7 L19,16 M15,3 L15,7 L19,7 M8,11 L15,11 M8,14 L13,14 M8,17 L11,17 M15,17 L21,23 M17,15 A4,4 0 1 0 17,23 A4,4 0 1 0 17,15"
        };
        return new Viewbox { Width = 36, Height = 36, Stretch = Stretch.Uniform, Child = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(data), Stroke = brush, StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Fill = Brushes.Transparent
        } };
    }

}
