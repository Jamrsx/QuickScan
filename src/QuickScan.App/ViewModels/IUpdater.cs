namespace QuickScan.App.ViewModels;

public interface IUpdater
{
    string CurrentVersion { get; }
    /// <summary>Downloads a newer version if there is one. Returns its number, or null if this version is the latest.</summary>
    Task<string?> DownloadNewerAsync();
    /// <summary>Closes the app, installs the downloaded version and opens it.</summary>
    void InstallAndRestart();
}
