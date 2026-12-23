using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace QuickScan.App.Views;

/// <summary>Covers the window while the app starts: the emblem appears, the line grows, then the name slides out.</summary>
public partial class LoadingScreen : UserControl
{
    const double ShownSeconds = 5, FadeSeconds = 0.4;
    bool started;

    public event EventHandler? Finished;

    public LoadingScreen()
    {
        InitializeComponent();
        Loaded += (_, _) => Start();
    }

    void Start()
    {
        // Loaded can fire again, for example when the Windows theme changes.
        if (started) return;
        started = true;

        Progress.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0, 1, Seconds(ShownSeconds - FadeSeconds)));
        // Without this the keyboard could press the buttons underneath.
        Focusable = true;
        Focus();
        PreviewKeyDown += (_, e) => e.Handled = e.SystemKey != System.Windows.Input.Key.F4;

        if (SystemParameters.ClientAreaAnimation)
        {
            // The emblem starts in the middle and moves aside when the rest arrives.
            var toMiddle = (Logo.ActualWidth - Emblem.ActualWidth) / 2;
            Play(Emblem, OpacityProperty, 0, 1, 0.1, 0.5);
            Play(EmblemScale, ScaleTransform.ScaleXProperty, 0.85, 1, 0.1, 0.5);
            Play(EmblemScale, ScaleTransform.ScaleYProperty, 0.85, 1, 0.1, 0.5);
            Play(EmblemMove, TranslateTransform.XProperty, toMiddle, 0, 0.9, 0.5);
            Play(LineScale, ScaleTransform.ScaleYProperty, 0, 1, 1.3, 0.4);
            Play(WordsMove, TranslateTransform.XProperty, -Words.ActualWidth - Words.Margin.Left, 0, 1.6, 0.7);
            Play(Developer, OpacityProperty, 0, 1, 2.2, 0.4);
        }

        var fade = new DoubleAnimation(1, 0, Seconds(FadeSeconds)) { BeginTime = TimeSpan.FromSeconds(ShownSeconds - FadeSeconds) };
        fade.Completed += (_, _) =>
        {
            Visibility = Visibility.Collapsed;
            Finished?.Invoke(this, EventArgs.Empty);
        };
        BeginAnimation(OpacityProperty, fade);
    }

    /// <summary>Holds the first value until the animation's turn comes.</summary>
    static void Play(IAnimatable target, DependencyProperty property, double from, double to, double start, double length)
    {
        var frames = new DoubleAnimationUsingKeyFrames();
        frames.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        frames.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(start))));
        frames.KeyFrames.Add(new EasingDoubleKeyFrame(to, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(start + length)), new CubicEase { EasingMode = EasingMode.EaseOut }));
        target.BeginAnimation(property, frames);
    }

    static Duration Seconds(double seconds) => new(TimeSpan.FromSeconds(seconds));
}
