using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using QuickScan.App.ViewModels;

namespace QuickScan.App.Views;

/// <summary>Darkens the window except for one part, and explains that part.</summary>
public partial class TutorialOverlay : UserControl
{
    const double Around = 6, Gap = 14, Edge = 12;
    (Rect? Hole, Size Area, Size Bubble)? shown;
    TutorialTarget focusedAt;

    /// <summary>Finds the part of the window for a step. Null shows the step in the middle.</summary>
    public Func<TutorialTarget, FrameworkElement?>? FindTarget { get; set; }

    public TutorialOverlay()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) =>
        {
            CompositionTarget.Rendering -= OnRendering;
            if (!IsVisible) return;
            shown = null;
            CompositionTarget.Rendering += OnRendering;
            FocusNext();
        };
    }

    // Waits a moment, because the settings take the keyboard when they open.
    void FocusNext() => Dispatcher.BeginInvoke(NextButton.Focus, DispatcherPriority.ContextIdle);

    TutorialViewModel? Tutorial => DataContext as TutorialViewModel;

    // The parts move while the window is resized, a list scrolls or the settings slide in.
    void OnRendering(object? sender, EventArgs e)
    {
        if (Tutorial is not { } tutorial || ActualWidth == 0) return;
        if (tutorial.Target != focusedAt)
        {
            focusedAt = tutorial.Target;
            FocusNext();
        }
        var now = (Hole(FindTarget?.Invoke(tutorial.Target)), RenderSize, Bubble.RenderSize);
        if (now == shown) return;
        shown = now;
        Place(now.Item1);
    }

    Rect? Hole(FrameworkElement? target)
    {
        if (target is not { IsVisible: true }) return null;
        var rect = target.TransformToVisual(this).TransformBounds(new Rect(target.RenderSize));
        rect.Inflate(Around, Around);
        rect.Intersect(new Rect(RenderSize));
        return rect.IsEmpty ? null : rect;
    }

    void Place(Rect? hole)
    {
        var area = new Rect(RenderSize);
        Geometry shade = new RectangleGeometry(area);
        Ring.Visibility = hole is null ? Visibility.Collapsed : Visibility.Visible;
        if (hole is { } part)
        {
            shade = new CombinedGeometry(GeometryCombineMode.Exclude, shade, new RectangleGeometry(part, 10, 10));
            (Ring.Width, Ring.Height, Ring.Margin) = (part.Width, part.Height, new Thickness(part.X, part.Y, 0, 0));
        }
        Shade.Data = shade;

        var size = Bubble.RenderSize;
        var at = new Point((area.Width - size.Width) / 2, (area.Height - size.Height) / 2);
        if (hole is { } h)
        {
            if (h.Bottom + Gap + size.Height + Edge <= area.Height) at = new(h.X, h.Bottom + Gap);
            else if (h.Y - Gap - size.Height >= Edge) at = new(h.X, h.Y - Gap - size.Height);
            else if (h.Right + Gap + size.Width + Edge <= area.Width) at = new(h.Right + Gap, h.Y);
            else at = new(h.X - Gap - size.Width, Math.Max(h.Y, (area.Height - size.Height) / 2));
        }
        Bubble.Margin = new Thickness(
            Math.Max(Edge, Math.Min(at.X, area.Width - size.Width - Edge)),
            Math.Max(Edge, Math.Min(at.Y, area.Height - size.Height - Edge)), 0, 0);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        var command = e.Key switch
        {
            Key.Escape => Tutorial?.CloseCommand,
            Key.Right => Tutorial?.NextCommand,
            Key.Left => Tutorial?.BackCommand,
            _ => null,
        };
        if (command is null) return;
        command.Execute(null);
        e.Handled = true;
    }
}
