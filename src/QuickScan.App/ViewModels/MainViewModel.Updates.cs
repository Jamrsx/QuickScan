using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace QuickScan.App.ViewModels;

public partial class MainViewModel
{
    static readonly TimeSpan UpdateCheckInterval = TimeSpan.FromHours(4);
    DateTimeOffset nextUpdateCheck;

    public string AppTitle => updater is null ? "QuickScan" : $"QuickScan {updater.CurrentVersion}";

    /// <summary>The downloaded version that is waiting to be installed.</summary>
    [ObservableProperty] public partial string? NewVersion { get; private set; }

    async Task CheckForUpdateAsync()
    {
        if (updater is null || NewVersion is not null || time.GetUtcNow() < nextUpdateCheck) return;
        nextUpdateCheck = time.GetUtcNow() + UpdateCheckInterval;
        try { NewVersion = await updater.DownloadNewerAsync(); }
        catch (Exception)
        {
            // No internet, or GitHub is unreachable. Scanning doesn't need either, so just try again later.
        }
    }

    [RelayCommand]
    async Task UpdateNowAsync()
    {
        if (updater is null || NewVersion is null) return;
        if (Editor is not null)
        {
            await dialogs.ShowMessageAsync("Settings are open", "Save or close the button settings first, then update.");
            return;
        }
        if (!await CloseAsync()) return;
        try { updater.InstallAndRestart(); }
        catch (Exception)
        {
            await dialogs.ShowMessageAsync("Update not installed", "The update couldn't be installed. You can keep using this version. QuickScan tries again the next time you open it.");
        }
    }
}
