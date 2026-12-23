using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QuickScan.App.ViewModels;

namespace QuickScan.App.Views;

/// <summary>The angle picks the hue, and the distance from the middle picks how strong it is. Works with the mouse and the arrow keys.</summary>
public sealed class ColorWheel : FrameworkElement
{
    const double HueStep = 5, SaturationStep = 0.05, ThumbRadius = 8;

    public static readonly DependencyProperty HueProperty = Register(nameof(Hue));
    public static readonly DependencyProperty SaturationProperty = Register(nameof(Saturation));
    public static readonly DependencyProperty BrightnessProperty = Register(nameof(Brightness));

    BitmapSource? wheel;

    public ColorWheel()
    {
        Focusable = true;
        Cursor = Cursors.Cross;
    }

    public double Hue { get => (double)GetValue(HueProperty); set => SetValue(HueProperty, value); }
    public double Saturation { get => (double)GetValue(SaturationProperty); set => SetValue(SaturationProperty, value); }
    public double Brightness { get => (double)GetValue(BrightnessProperty); set => SetValue(BrightnessProperty, value); }

    /// <summary>Where the strongest colors start. The circle that marks the color stays inside the wheel.</summary>
    double Reach => Radius - ThumbRadius - 2;
    double Radius => Math.Min(ActualWidth, ActualHeight) / 2;
    Point Middle => new(ActualWidth / 2, ActualHeight / 2);

    static DependencyProperty Register(string name) => DependencyProperty.Register(name, typeof(double), typeof(ColorWheel),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    protected override void OnRender(DrawingContext drawing)
    {
        if (Radius <= 0) return;
        var pixels = (int)Math.Ceiling(Radius * 2 * VisualTreeHelper.GetDpi(this).DpiScaleX);
        if (wheel?.PixelWidth != pixels) wheel = Draw(pixels, Reach / Radius);
        drawing.DrawImage(wheel, new Rect(Middle.X - Radius, Middle.Y - Radius, Radius * 2, Radius * 2));
        // Black over the full-brightness wheel gives exactly the darker colors.
        drawing.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * (1 - Brightness)), 0, 0, 0)), null, Middle, Radius, Radius);

        var angle = Hue * Math.PI / 180;
        var reach = Saturation * Reach;
        var thumb = new Point(Middle.X + Math.Cos(angle) * reach, Middle.Y - Math.Sin(angle) * reach);
        var fill = (Color)ColorConverter.ConvertFromString(Appearance.FromWheel(Hue, Saturation, Brightness));
        drawing.DrawEllipse(null, new Pen(Brushes.Black, 1), thumb, ThumbRadius + 1.5, ThumbRadius + 1.5);
        drawing.DrawEllipse(new SolidColorBrush(fill), new Pen(Brushes.White, 2), thumb, ThumbRadius, ThumbRadius);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Focus();
        CaptureMouse();
        Pick(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (IsMouseCaptured) Pick(e.GetPosition(this));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();

    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Left: SetCurrentValue(HueProperty, (Hue + HueStep) % 360); break;
            case Key.Right: SetCurrentValue(HueProperty, (Hue - HueStep + 360) % 360); break;
            case Key.Up: SetCurrentValue(SaturationProperty, Math.Min(1, Saturation + SaturationStep)); break;
            case Key.Down: SetCurrentValue(SaturationProperty, Math.Max(0, Saturation - SaturationStep)); break;
            default: return;
        }
        e.Handled = true;
    }

    public void Pick(Point point)
    {
        var (x, y) = (point.X - Middle.X, Middle.Y - point.Y);
        SetCurrentValue(HueProperty, (Math.Atan2(y, x) * 180 / Math.PI + 360) % 360);
        SetCurrentValue(SaturationProperty, Math.Min(1, Math.Sqrt(x * x + y * y) / Reach));
    }

    static BitmapSource Draw(int size, double reach)
    {
        var pixels = new byte[size * size * 4];
        var radius = size / 2.0;
        for (var row = 0; row < size; row++)
        {
            for (var column = 0; column < size; column++)
            {
                var (x, y) = (column + 0.5 - radius, radius - row - 0.5);
                var distance = Math.Sqrt(x * x + y * y);
                var alpha = Math.Clamp(radius - distance, 0, 1); // a soft edge
                if (alpha == 0) continue;
                var hex = Appearance.FromWheel((Math.Atan2(y, x) * 180 / Math.PI + 360) % 360, Math.Min(1, distance / (radius * reach)), 1);
                var color = Convert.ToInt32(hex[1..], 16);
                var i = (row * size + column) * 4;
                (pixels[i], pixels[i + 1], pixels[i + 2]) = ((byte)color, (byte)(color >> 8), (byte)(color >> 16));
                pixels[i + 3] = (byte)(255 * alpha);
            }
        }
        var image = BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, pixels, size * 4);
        image.Freeze();
        return image;
    }
}
