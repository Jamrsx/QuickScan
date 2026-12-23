using Velopack;

namespace QuickScan.App;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Has to run first: the installer, updater and uninstaller start the app with their own arguments.
        // Waiting updates are installed in App.OnStartup instead, once it's certain that no other copy is scanning.
        VelopackApp.Build().SetAutoApplyOnStartup(false).Run();
        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
