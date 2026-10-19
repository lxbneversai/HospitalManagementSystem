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
        var root = new StackPanel();
        var welcome = Card(); welcome.Background = new SolidColorBrush(Color.FromRgb(228, 242, 255));
        welcome.Padding = new Thickness(20, 10, 16, 10); welcome.Margin = new Thickness(0, 0, 0, 2);
        var hero = new Grid { MinHeight = 96 }; hero.ColumnDefinitions.Add(new ColumnDefinition()); hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
        var heroText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        heroText.Children.Add(new TextBlock { Text = $"Chào mừng, BS. {_profile!.FullName}!", FontSize = 22, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(20, 54, 92)), TextWrapping = TextWrapping.Wrap });
        heroText.Children.Add(new TextBlock { Text = "Chúc bác sĩ một ngày làm việc hiệu quả!", FontSize = 14, Foreground = new SolidColorBrush(Color.FromRgb(82, 113, 149)), Margin = new Thickness(0, 4, 0, 0) });
        heroText.Children.Add(new TextBlock { Text = "Hãy chọn chức năng bên dưới để bắt đầu.", FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(103, 130, 162)), Margin = new Thickness(0, 2, 0, 0) });
        hero.Children.Add(heroText);
        var hospital = BuildHospitalIllustration();
        Grid.SetColumn(hospital, 1); hero.Children.Add(hospital); welcome.Child = hero;
        root.Children.Add(welcome);
        var grid = new UniformGrid { Columns = 4, Margin = new Thickness(-6, 4, -6, 0) };
        var cards = new[]
        {
            ("appointments", "Lịch khám được phân công", "Xem danh sách lịch khám của bác sĩ", "▣", Color.FromRgb(225, 239, 255), Color.FromRgb(24, 119, 230)),
            ("patients", "Quản lý thông tin bệnh nhân", "Xem và cập nhật thông tin bệnh nhân", "♧", Color.FromRgb(225, 248, 237), Color.FromRgb(24, 173, 112)),
            ("create", "Tạo hồ sơ bệnh án", "Tạo mới hồ sơ bệnh án sau khi khám", "✚", Color.FromRgb(242, 231, 255), Color.FromRgb(137, 65, 220)),
            ("update", "Cập nhật hồ sơ bệnh án", "Cập nhật thông tin hồ sơ bệnh án", "▱", Color.FromRgb(255, 240, 222), Color.FromRgb(237, 144, 28)),
            ("records", "Tra cứu hồ sơ bệnh án", "Tìm kiếm và xem lịch sử khám chữa bệnh", "⌕", Color.FromRgb(255, 231, 232), Color.FromRgb(218, 61, 71))
        };
        foreach (var (route, title, desc, icon, iconBackground, iconForeground) in cards)
        {
            var cardContent = new StackPanel();
            cardContent.Children.Add(new Border { Background = new SolidColorBrush(iconBackground), CornerRadius = new CornerRadius(10), Width = 42, Height = 42, HorizontalAlignment = HorizontalAlignment.Left, Child = BuildCardIcon(route, new SolidColorBrush(iconForeground)) });
            cardContent.Children.Add(new TextBlock { Text = title, FontSize = 11.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0), Foreground = new SolidColorBrush(Color.FromRgb(24, 53, 88)) });
            cardContent.Children.Add(new TextBlock { Text = desc, Foreground = new SolidColorBrush(Color.FromRgb(102, 126, 156)), Margin = new Thickness(0, 4, 14, 0), TextWrapping = TextWrapping.Wrap, FontSize = 10.5 });
            var button = new Button { Content = cardContent, Tag = route, Margin = new Thickness(6), Padding = new Thickness(11), Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(216, 231, 248)), BorderThickness = new Thickness(1), HorizontalContentAlignment = HorizontalAlignment.Left, VerticalContentAlignment = VerticalAlignment.Top, MinHeight = 116, Cursor = Cursors.Hand };
            button.Click += async (_, _) => await NavigateAsync(route); grid.Children.Add(button);
        }
        root.Children.Add(grid); return root;
    }

    private static UIElement BuildCardIcon(string route, Brush brush)
    {
        var data = route switch
        {
            "appointments" => "M5,5 L19,5 L19,20 L5,20 Z M8,3 L8,7 M16,3 L16,7 M5,9 L19,9 M8,12 L10,12 M13,12 L16,12 M8,15 L10,15",
            "patients" => "M10,11 A3,3 0 1 0 10,5 A3,3 0 1 0 10,11 M17,12 A2.5,2.5 0 1 0 17,7 M3,20 C3,15 6,13 10,13 C14,13 17,15 17,20 Z M15,14 C18,14 21,16 21,20",
            "create" => "M6,3 L15,3 L19,7 L19,21 L6,21 Z M15,3 L15,7 L19,7 M9,13 L16,13 M12.5,9.5 L12.5,16.5",
            "update" => "M3,7 L10,7 L12,9 L21,9 L21,19 L3,19 Z M3,7 L3,5 L10,5 L12,7",
            _ => "M5,3 L15,3 L19,7 L19,16 M15,3 L15,7 L19,7 M8,11 L15,11 M8,14 L13,14 M8,17 L11,17 M15,17 L21,23 M17,15 A4,4 0 1 0 17,23 A4,4 0 1 0 17,15"
        };
        return new Viewbox { Width = 24, Height = 24, Stretch = Stretch.Uniform, Child = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(data), Stroke = brush, StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Fill = Brushes.Transparent
        } };
    }

    private static UIElement BuildHospitalIllustration()
    {
        var art = new Canvas { Width = 220, Height = 104, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, ClipToBounds = true };
        var sky = new SolidColorBrush(Color.FromRgb(224, 241, 255));
        void Rect(double x, double y, double width, double height, Brush fill, double radius = 0)
        {
            var shape = new Rectangle { Width = width, Height = height, Fill = fill, RadiusX = radius, RadiusY = radius };
            Canvas.SetLeft(shape, x); Canvas.SetTop(shape, y); art.Children.Add(shape);
        }
        void Circle(double x, double y, double size, Brush fill)
        {
            var shape = new Ellipse { Width = size, Height = size, Fill = fill };
            Canvas.SetLeft(shape, x); Canvas.SetTop(shape, y); art.Children.Add(shape);
        }
        Circle(10, 8, 22, Brushes.White); Circle(23, 3, 28, Brushes.White); Circle(40, 10, 20, Brushes.White);
        Circle(167, 13, 20, Brushes.White); Circle(180, 6, 27, Brushes.White); Circle(197, 14, 18, Brushes.White);
        var green = new SolidColorBrush(Color.FromRgb(115, 208, 177));
        Circle(2, 61, 35, green); Circle(18, 53, 30, green); Circle(191, 59, 36, green); Circle(174, 52, 30, green);
        Rect(34, 37, 151, 67, new SolidColorBrush(Color.FromRgb(174, 218, 246)), 3);
        Rect(61, 25, 96, 79, Brushes.White, 3);
        Rect(75, 34, 68, 70, new SolidColorBrush(Color.FromRgb(226, 244, 255)));
        Rect(91, 18, 27, 86, new SolidColorBrush(Color.FromRgb(91, 176, 229)), 2);
        Rect(84, 21, 42, 7, new SolidColorBrush(Color.FromRgb(91, 176, 229)), 2);
        Rect(97, 33, 15, 26, Brushes.White, 2);
        Rect(101, 37, 7, 18, new SolidColorBrush(Color.FromRgb(239, 70, 82)));
        Rect(96, 42, 17, 7, new SolidColorBrush(Color.FromRgb(239, 70, 82)));
        for (var i = 0; i < 3; i++)
        {
            Rect(79 + i * 19, 65, 9, 9, new SolidColorBrush(Color.FromRgb(123, 192, 232)), 1);
            Rect(79 + i * 19, 82, 9, 9, new SolidColorBrush(Color.FromRgb(123, 192, 232)), 1);
        }
        Rect(0, 98, 220, 6, new SolidColorBrush(Color.FromRgb(146, 214, 186)));
        return art;
    }

}