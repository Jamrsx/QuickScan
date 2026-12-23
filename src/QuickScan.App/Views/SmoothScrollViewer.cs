using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace QuickScan.App.Views;

/// <summary>
/// Scrolls as far as the wheel or touchpad really moved. The standard one scrolls a whole notch for every
/// message, which makes touchpads race. It also keeps the wheel from changing a drop-down's value on the way.
/// </summary>
public class SmoothScrollViewer : ScrollViewer
{
    const double DistancePerNotch = 48;

    public SmoothScrollViewer() => SetResourceReference(StyleProperty, typeof(ScrollViewer));

    public static double WheelDistance(int delta) => -delta * DistancePerNotch / Mouse.MouseWheelDeltaForOneLine;

    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        base.OnPreviewMouseWheel(e);
        // An open drop-down list is not a visual child. It scrolls by itself.
        if (e.Handled || e.OriginalSource is not Visual source || !IsAncestorOf(source)) return;
        // Add to the target, not the shown offset: several messages can arrive before the next layout.
        target = Math.Clamp((pending ? target : VerticalOffset) + WheelDistance(e.Delta), 0, ScrollableHeight);
        pending = true;
        ScrollToVerticalOffset(target);
        e.Handled = true;
    }

    protected override void OnScrollChanged(ScrollChangedEventArgs e)
    {
        pending = false;
        base.OnScrollChanged(e);
    }

    double target;
    bool pending;
}
