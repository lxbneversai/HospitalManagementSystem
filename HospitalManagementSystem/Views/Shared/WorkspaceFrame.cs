using System.Windows;
using System.Windows.Controls;

namespace HospitalManagementSystem.Views.Shared;

// Một khung duy nhất cho các module, nội dung từng vai trò giữ tên và sự kiện riêng.
public sealed class WorkspaceFrame : Control
{
    public static readonly DependencyProperty NavigationProperty = DependencyProperty.Register(
        nameof(Navigation), typeof(UIElement), typeof(WorkspaceFrame), new PropertyMetadata(null));
    public static readonly DependencyProperty HeaderProperty = DependencyProperty.Register(
        nameof(Header), typeof(UIElement), typeof(WorkspaceFrame), new PropertyMetadata(null));
    public static readonly DependencyProperty PageProperty = DependencyProperty.Register(
        nameof(Page), typeof(UIElement), typeof(WorkspaceFrame), new PropertyMetadata(null));
    public static readonly DependencyProperty StatusProperty = DependencyProperty.Register(
        nameof(Status), typeof(UIElement), typeof(WorkspaceFrame), new PropertyMetadata(null));

    public UIElement? Navigation { get => (UIElement?)GetValue(NavigationProperty); set => SetValue(NavigationProperty, value); }
    public UIElement? Header { get => (UIElement?)GetValue(HeaderProperty); set => SetValue(HeaderProperty, value); }
    public UIElement? Page { get => (UIElement?)GetValue(PageProperty); set => SetValue(PageProperty, value); }
    public UIElement? Status { get => (UIElement?)GetValue(StatusProperty); set => SetValue(StatusProperty, value); }

    public void ScrollToTop() => (GetTemplateChild("PART_PageScroller") as ScrollViewer)?.ScrollToTop();
}
