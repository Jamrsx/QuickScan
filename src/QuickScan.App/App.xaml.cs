using System.Windows;
using System.Windows.Threading;
using QuickScan.App.ViewModels;
using QuickScan.App.Views;
using QuickScan.Core;
using Wpf.Ui.Appearance;

namespace QuickScan.App;

public partial class App : Application
{
    const string InstanceName = "QuickScan.SingleInstance";
    static readonly TimeSpan KeepAbandonedPages = TimeSpan.FromDays(7);

    Mutex? instance;
    EventWaitHandle? showWindow;
    WiaScanner? scanner;

    /// <summary>Set QUICKSCAN_DATA to use another settings folder, for example while testing.</summary>
    static string DataFolder => Environment.GetEnvironmentVariable("QUICKSCAN_DATA") is { Length: > 0 } custom
        ? custom
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QuickScan");

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        instance = new Mutex(true, InstanceName, out var isFirst);
        showWindow = new EventWaitHandle(false, EventResetMode.AutoReset, InstanceName + ".Show");
        if (!isFirst)
        {
            showWindow.Set();
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnUnhandledException;
        var updater = new VelopackUpdater();
        updater.InstallWaitingVersion(e.Args);
        var theme = new ThemeViewModel(DataFolder, () => ApplicationThemeManager.GetAppTheme() == ApplicationTheme.Dark, ShowTheme);
        if (theme.Chosen is { } dark) ShowTheme(dark);
        else ApplicationThemeManager.ApplySystemTheme();
        DeleteAbandonedPages();

        scanner = new WiaScanner();
        var dialogs = new WpfDialogs();
        var main = new MainViewModel(scanner, new ButtonStore(DataFolder), new DocumentSaver(), TimeProvider.System, dialogs, updater)
        {
            Activation = new ActivationViewModel(new Activation(DataFolder)),
            Theme = theme,
            Tutorial = new TutorialViewModel(DataFolder),
        };
        var window = new MainWindow(main, dialogs);
        MainWindow = window;
        SessionEnding += (_, ending) =>
        {
            if (!main.HasUnsavedWork) return;
            // Hold the sign-out or shutdown, and ask what to do with the pages.
            ending.Cancel = true;
            Dispatcher.BeginInvoke(window.Close);
        };
        window.Show();
        ThreadPool.RegisterWaitForSingleObject(showWindow, (_, _) => Dispatcher.BeginInvoke(window.BringForward), null, Timeout.Infinite, false);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        scanner?.Dispose();
        base.OnExit(e);
    }

    static void ShowTheme(bool dark)
    {
        // From now on the user's choice counts, not Windows'.
        if (Current.MainWindow is { IsLoaded: true } window) SystemThemeWatcher.UnWatch(window);
        ApplicationThemeManager.Apply(dark ? ApplicationTheme.Dark : ApplicationTheme.Light, Views.MainWindow.Backdrop);
    }

    static void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        try
        {
            Directory.CreateDirectory(DataFolder);
            File.AppendAllText(Path.Combine(DataFolder, "error.log"), $"{DateTime.Now:s} {e.Exception}{Environment.NewLine}");
        }
        catch (IOException) { }
        MessageBox.Show("Something went wrong. If it keeps happening, close QuickScan and open it again.", "QuickScan");
        // Without a window there is nothing to go back to.
        if (Current.MainWindow is not { IsLoaded: true }) Current.Shutdown(1);
    }

    /// <summary>Page images stay behind only if the PC or the app stopped during a scan.</summary>
    static void DeleteAbandonedPages()
    {
        var root = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "QuickScan"));
        if (!root.Exists) return;
        foreach (var folder in root.EnumerateDirectories().Where(d => d.LastWriteTimeUtc < DateTime.UtcNow - KeepAbandonedPages))
        {
            try { folder.Delete(true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}
