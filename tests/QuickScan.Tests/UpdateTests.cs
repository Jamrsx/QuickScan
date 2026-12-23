using Microsoft.Extensions.Time.Testing;
using QuickScan.App.ViewModels;
using QuickScan.Core;

namespace QuickScan.Tests;

public sealed class UpdateTests : IDisposable
{
    sealed class FakeUpdater : IUpdater
    {
        public string? Newer { get; set; }
        public bool Offline { get; set; }
        public int Checks { get; private set; }
        public int Restarts { get; private set; }
        public string CurrentVersion => "1.0.0";
        public Task<string?> DownloadNewerAsync()
        {
            Checks++;
            return Offline ? Task.FromException<string?>(new System.Net.Http.HttpRequestException("offline")) : Task.FromResult(Newer);
        }
        public void InstallAndRestart() => Restarts++;
    }

    sealed class Dialogs : IDialogs
    {
        public List<string> Messages { get; } = [];
        public CloseChoice Close { get; set; }
        public Task ShowMessageAsync(string title, string message) { Messages.Add(message); return Task.CompletedTask; }
        public Task<bool> ConfirmAsync(string title, string message, string confirmText) => Task.FromResult(true);
        public Task<string?> AskNameAsync(ScanButton button) => Task.FromResult<string?>(null);
        public Task<SaveChoice> AskSaveProblemAsync(Exception error) => Task.FromResult(SaveChoice.Discard);
        public Task<CloseChoice> AskCloseAsync(int pages) => Task.FromResult(Close);
        public string? PickFolder(string current) => null;
        public void Open(string path) { }
    }

    readonly TestFolder folder = new();
    readonly FakeScanner scanner = new();
    readonly FakeUpdater updater = new();
    readonly Dialogs dialogs = new();
    readonly FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero));

    public void Dispose() => folder.Dispose();

    async Task<MainViewModel> StartAsync()
    {
        var store = new ButtonStore(folder.File("settings"));
        store.Save([ScanButton.CreateDefault(ButtonType.AutoContinuous) with { Name = "all", FileName = "all", Folder = folder.File("scans") }]);
        var main = new MainViewModel(scanner, store, new DocumentSaver(), time, dialogs, updater);
        await main.InitializeAsync();
        await main.TickAsync();
        return main;
    }

    [Fact]
    public async Task NewerVersion_IsOffered_AndInstalledOnRequest()
    {
        updater.Newer = "1.1.0";
        var main = await StartAsync();
        Assert.Equal(("1.1.0", 0), (main.NewVersion, updater.Restarts));
        await main.UpdateNowCommand.ExecuteAsync(null);
        Assert.Equal(1, updater.Restarts);
    }

    [Fact]
    public async Task Offline_IsSilent_AndTriedAgainLater()
    {
        updater.Offline = true;
        var main = await StartAsync();
        await main.TickAsync();
        Assert.Equal((null, 1, 0), (main.NewVersion, updater.Checks, dialogs.Messages.Count));
        (updater.Offline, updater.Newer) = (false, "1.1.0");
        time.Advance(TimeSpan.FromHours(4));
        await main.TickAsync();
        Assert.Equal(("1.1.0", 2), (main.NewVersion, updater.Checks));
    }

    [Theory]
    [InlineData(CloseChoice.GoBack, 0)]
    [InlineData(CloseChoice.Save, 1)]
    public async Task UnsavedPages_AreAskedAboutBeforeUpdating(CloseChoice choice, int restarts)
    {
        updater.Newer = "1.1.0";
        var main = await StartAsync();
        scanner.Sheets = 1;
        await main.ToggleAutoCommand.ExecuteAsync(main.Cards[0]);
        time.Advance(TimeSpan.FromSeconds(2));
        await main.TickAsync();
        Assert.Equal(1, main.UnsavedPageCount);
        dialogs.Close = choice;
        await main.UpdateNowCommand.ExecuteAsync(null);
        Assert.Equal(restarts, updater.Restarts);
    }

    [Fact]
    public async Task OpenSettings_AreNotLostToAnUpdate()
    {
        updater.Newer = "1.1.0";
        var main = await StartAsync();
        await main.NewCommand.ExecuteAsync(null);
        await main.UpdateNowCommand.ExecuteAsync(null);
        Assert.Equal((0, 1), (updater.Restarts, dialogs.Messages.Count));
        Assert.NotNull(main.Editor);
    }
}
