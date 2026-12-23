using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using QuickScan.App.Views;

namespace QuickScan.Tests;

public class SmoothScrollViewerTests
{
    // A mouse sends 120 per notch. A touchpad sends many small steps, which must not count as whole notches.
    [Theory]
    [InlineData(-120, 48)]
    [InlineData(120, -48)]
    [InlineData(-12, 4.8)]
    public void Distance_FollowsHowFarTheWheelMoved(int delta, double expected) =>
        Assert.Equal(expected, SmoothScrollViewer.WheelDistance(delta), 3);

    [Fact]
    public void TouchpadSteps_AddUpToOneNotch_EvenBeforeTheNextLayout() => OnUiThread(() =>
    {
        var (viewer, _) = Show();
        for (var i = 0; i < 10; i++) Turn((UIElement)viewer.Content, -12);
        viewer.UpdateLayout();
        Assert.Equal(48, viewer.VerticalOffset, 3);
        Turn((UIElement)viewer.Content, 120);
        viewer.UpdateLayout();
        Assert.Equal(0, viewer.VerticalOffset, 3);
    });

    [Fact]
    public void WheelOverADropDown_ScrollsAndKeepsItsValue() => OnUiThread(() =>
    {
        var (viewer, box) = Show();
        Turn(box, -120);
        viewer.UpdateLayout();
        Assert.Equal((48.0, 0), (viewer.VerticalOffset, box.SelectedIndex));
    });

    static (SmoothScrollViewer, ComboBox) Show()
    {
        var box = new ComboBox { ItemsSource = new[] { "PDF", "JPEG" }, SelectedIndex = 0 };
        var viewer = new SmoothScrollViewer { Content = new StackPanel { Children = { box, new Border { Height = 2000 } } } };
        viewer.Measure(new Size(300, 400));
        viewer.Arrange(new Rect(0, 0, 300, 400));
        viewer.UpdateLayout();
        return (viewer, box);
    }

    /// <summary>Sends what Windows sends: the tunneling event, then the bubbling one if nobody handled it.</summary>
    static void Turn(UIElement over, int delta)
    {
        var preview = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, delta) { RoutedEvent = UIElement.PreviewMouseWheelEvent };
        over.RaiseEvent(preview);
        if (!preview.Handled) over.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, delta) { RoutedEvent = UIElement.MouseWheelEvent });
    }

    static void OnUiThread(Action test)
    {
        Exception? error = null;
        var thread = new Thread(() => error = Record.Exception(test));
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null) throw new Xunit.Sdk.XunitException(error.ToString());
    }
}
