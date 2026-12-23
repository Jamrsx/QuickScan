using System.Reflection;
using QuickScan.App.ViewModels;
using Velopack;
using Velopack.Sources;

namespace QuickScan.App;

/// <summary>Gets new versions from the project's GitHub releases. Does nothing in a copy that wasn't installed.</summary>
public sealed class VelopackUpdater : IUpdater
{
    const string JustUpdated = "--updated";
    readonly UpdateManager manager = CreateManager();
    VelopackAsset? ready;

    public string CurrentVersion => manager.CurrentVersion?.ToString() ?? Assembly.GetExecutingAssembly().GetName().Version!.ToString(3);

    public async Task<string?> DownloadNewerAsync()
    {
        if (!manager.IsInstalled) return null;
        if (await manager.CheckForUpdatesAsync() is not { } update) return null;
        await manager.DownloadUpdatesAsync(update);
        ready = update.TargetFullRelease;
        return ready.Version.ToString();
    }

    public void InstallAndRestart() => manager.ApplyUpdatesAndRestart(ready!, [JustUpdated]);

    /// <summary>
    /// Installs a version that was downloaded earlier. Installing closes every running QuickScan,
    /// so call this only when no other copy is open: it could be scanning.
    /// </summary>
    public void InstallWaitingVersion(string[] args)
    {
        // Don't loop if installing failed a moment ago.
        if (args.Contains(JustUpdated)) return;
        if (manager.IsInstalled && manager.UpdatePendingRestart is { } waiting) manager.ApplyUpdatesAndRestart(waiting, [JustUpdated]);
    }

    /// <summary>The address is set in QuickScan.App.csproj. Building with -p:UpdateFeed=FOLDER tests updates without publishing.</summary>
    static UpdateManager CreateManager()
    {
        var feed = Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "UpdateFeed").Value!;
        return feed.StartsWith("https://github.com/", StringComparison.Ordinal)
            ? new UpdateManager(new GithubSource(feed, null, false))
            : new UpdateManager(feed);
    }
}
