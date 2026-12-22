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

    readonly MainViewModel main;
    readonly WpfDialogs dialogs;
    readonly DispatcherTimer timer = new() { Interval = TickInterval };
    int ticks;
    bool readyToClose, asking;

    public MainWindow(MainViewModel main, WpfDialogs dialogs)
    {
        (this.main, this.dialogs) = (main, dialogs);
        SystemThemeWatcher.Watch(this);
        InitializeComponent();
        DataContext = main;
        ButtonCards.Collection = main.Cards;
        dialogs.Host = DialogHost;
        main.PropertyChanged += OnMainChanged;
        timer.Tick += OnTick;
        Loaded += async (_, _) =>
        {
            timer.Start();
            await main.InitializeAsync();
        };
    }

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
        if (readyToClose || main.UnsavedPageCount == 0) return;
        e.Cancel = true;
        if (asking) return;
        asking = true;
        readyToClose = await main.CloseAsync(await dialogs.AskCloseAsync(main.UnsavedPageCount));
        asking = false;
        if (readyToClose) _ = Dispatcher.BeginInvoke(Close);
    }
}
