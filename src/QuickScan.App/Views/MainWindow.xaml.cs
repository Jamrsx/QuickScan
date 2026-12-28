using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using QuickScan.App.ViewModels;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace QuickScan.App.Views;

public partial class MainWindow : FluentWindow
{
    static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(500);
    const int TicksPerScannerCheck = 4;

    /// <summary>Windows 10 has no Mica background. Without this the window could end up with no background at all.</summary>
    public static WindowBackdropType Backdrop { get; } =
        OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) ? WindowBackdropType.Mica : WindowBackdropType.None;

    readonly MainViewModel main;
    readonly DispatcherTimer timer = new() { Interval = TickInterval };
    int ticks;
    TutorialTarget pointedAt;
    bool readyToClose, asking, loaded, initialized;

    public MainWindow(MainViewModel main, WpfDialogs dialogs)
    {
        this.main = main;
        if (main.Theme?.Chosen is null) SystemThemeWatcher.Watch(this, Backdrop);
        ApplicationThemeManager.Changed += (_, _) => main.Theme?.Refresh();
        InitializeComponent();
        WindowBackdropType = Backdrop;
        DataContext = main;
        ButtonCards.Collection = main.Cards;
        dialogs.Host = DialogHost;
        main.PropertyChanged += OnMainChanged;
        timer.Tick += OnTick;
        Loading.Finished += (_, _) =>
        {
            ActivationPage.FocusKey();
            loaded = true;
            StartTutorialIfNew();
        };
        TutorialPage.FindTarget = FindTutorialTarget;
        if (main.Activation is { } key) key.PropertyChanged += (_, _) => StartTutorialIfNew();
        Loaded += async (_, _) =>
        {
            timer.Start();
            if (main.Activation is { } activation) await activation.CheckAsync();
            await main.InitializeAsync();
            initialized = true;
            StartTutorialIfNew();
        };
    }

    /// <summary>Waits until the loading screen, the activation and any message at the start are done.</summary>
    void StartTutorialIfNew()
    {
        if (loaded && initialized && main.Activation is not { IsActivated: false }) main.Tutorial?.StartIfNew();
    }

    FrameworkElement? FindTutorialTarget(TutorialTarget target)
    {
        var card = target switch
        {
            TutorialTarget.Scanner => ScannerBar,
            TutorialTarget.Settings => EditorPanel,
            TutorialTarget.Help => HelpButton,
            TutorialTarget.FirstButton when main.Cards.Count > 0 => CardAt(main.Cards.IndexOf(main.Cards.FirstOrDefault(c => c.IsNormal) ?? main.Cards[0])),
            TutorialTarget.NewButton => CardAt(main.Cards.Count),
            _ => null,
        };
        if (target != pointedAt)
        {
            pointedAt = target;
            if (target is TutorialTarget.FirstButton or TutorialTarget.NewButton) card?.BringIntoView();
        }
        return card;
    }

    /// <summary>The card itself, without the space around it.</summary>
    FrameworkElement? CardAt(int index) =>
        CardList.ItemContainerGenerator.ContainerFromIndex(index) is { } container && VisualTreeHelper.GetChildrenCount(container) > 0
            ? VisualTreeHelper.GetChild(container, 0) as FrameworkElement : null;

    public void BringForward()
    {
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = false;
    }

    async void OnTick(object? sender, EventArgs e)
    {
        if (++ticks % TicksPerScannerCheck == 0) _ = main.RefreshScannersAsync();
        await main.TickAsync();
    }

    void OnMainChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.Editor) || main.Editor is null || !SystemParameters.ClientAreaAnimation) return;
        var slide = new DoubleAnimation(48, 0, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        EditorPanel.RenderTransform.BeginAnimation(TranslateTransform.XProperty, slide);
    }

    protected override async void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (readyToClose || main.CanCloseNow) return;
        e.Cancel = true;
        if (asking) return;
        asking = true;
        try { readyToClose = await main.CloseAsync(); }
        finally { asking = false; }
        if (readyToClose) _ = Dispatcher.BeginInvoke(Close);
    }
}
