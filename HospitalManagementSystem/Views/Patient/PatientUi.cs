using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using HospitalManagementSystem.Models.Patient;

namespace HospitalManagementSystem.Views.Patient;

internal static class PatientUi
{
    public static Window Dialog(DependencyObject source, string title, double width = 650)
    {
        var window = new Window
        {
            Title = title, Width = width, SizeToContent = SizeToContent.Height,
            MaxHeight = Math.Max(400, SystemParameters.WorkArea.Height - 60),
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = Window.GetWindow(source),
            ResizeMode = ResizeMode.NoResize, Background = new SolidColorBrush(Color.FromRgb(246,250,255)),
            FontFamily = new FontFamily("Segoe UI"), FontSize = 14
        };
        return window;
    }
    public static StackPanel DialogBody(Window dialog, string title)
    {
        var body = new StackPanel { Margin = new Thickness(28) };
        body.Children.Add(new TextBlock { Text = title, FontSize = 23, FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(23,51,79)), Margin = new Thickness(0,0,0,20), TextWrapping = TextWrapping.Wrap });
        dialog.Content = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        return body;
    }
    public static void Detail(Panel body, string label, string? value)
    {
        body.Children.Add(new TextBlock { Text = label, Foreground = Brushes.SlateGray, FontSize = 12, Margin = new Thickness(0,10,0,5) });
        body.Children.Add(new TextBlock { Text = string.IsNullOrWhiteSpace(value) ? "Chưa có thông tin" : value,
            TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Color.FromRgb(23,51,79)), FontSize = 15 });
    }
    public static Button Button(string label, Action action, bool primary = false)
    {
        var button = new Button { Content = label, Margin = new Thickness(0,18,0,0), Padding = new Thickness(16,10,16,10),
            Style = (Style)Application.Current.FindResource(primary ? "PrimaryButton" : "LinkButton") };
        button.Click += (_, _) => action(); return button;
    }

    // In qua hộp thoại hệ thống; chọn Microsoft Print to PDF để lưu tệp PDF có đầy đủ tiếng Việt.
    // FlowDocument tự phân trang cho chẩn đoán/đơn thuốc dài, không chụp màn hình giao diện.
    public static void PrintRecord(PatientProfile profile, PatientMedicalRecord record)
    {
        var print = new PrintDialog();
        if (print.ShowDialog() != true) return;
        var document = CreateRecordDocument(profile, record);
        document.PageHeight = print.PrintableAreaHeight; document.PageWidth = print.PrintableAreaWidth;
        print.PrintDocument(((IDocumentPaginatorSource)document).DocumentPaginator, "Phiếu kết quả khám " + record.Code);
    }

    internal static FlowDocument CreateRecordDocument(PatientProfile profile, PatientMedicalRecord record)
    {
        var document = new FlowDocument { FontFamily = new FontFamily("Segoe UI"), FontSize = 13,
            PagePadding = new Thickness(45), ColumnWidth = double.PositiveInfinity, Language = System.Windows.Markup.XmlLanguage.GetLanguage("vi-VN") };
        document.Blocks.Add(new Paragraph(new Run("PHIẾU KẾT QUẢ KHÁM BỆNH")) { FontSize = 22, FontWeight = FontWeights.Bold });
        Add("Họ và tên", profile.FullName); Add("Mã bệnh nhân", profile.PatientCode);
        Add("Ngày sinh", profile.DateOfBirth.ToString("dd/MM/yyyy")); Add("Mã bệnh án", record.Code);
        Add("Ngày khám", record.DateLabel); Add("Bác sĩ", record.DoctorName); Add("Chuyên khoa", record.Specialty);
        Add("Chẩn đoán", record.Diagnosis); Add("Đơn thuốc và hướng dẫn sử dụng", record.Prescription);
        Add("Ghi chú điều trị", record.TreatmentNotes);
        return document;
        void Add(string title, string? value)
        {
            document.Blocks.Add(new Paragraph(new Run(title)) { FontWeight = FontWeights.Bold, Margin = new Thickness(0,14,0,3), KeepWithNext = true });
            document.Blocks.Add(new Paragraph(new Run(string.IsNullOrWhiteSpace(value) ? "Chưa có thông tin" : value)) { Margin = new Thickness(0,0,0,4) });
        }
    }
}
