using Microsoft.Extensions.Time.Testing;
using QuickScan.App.ViewModels;
using QuickScan.Core;

namespace QuickScan.Tests;

public sealed class MainViewModelTests : IDisposable
{
    sealed class FakeDialogs : IDialogs
    {
        public List<string> Messages { get; } = [];
        public bool Confirm { get; set; } = true;
        public string? Name { get; set; }
        public Queue<SaveChoice> SaveChoices { get; } = [];
        public string? Folder { get; set; }
        public Action? OnSaveProblem { get; set; }
        public Action? OnMessage { get; set; }
        public Task ShowMessageAsync(string title, string message) { OnMessage?.Invoke(); Messages.Add(message); return Task.CompletedTask; }
        public async Task<bool> ConfirmAsync(string title, string message, string confirmText) { if (DuringQuestion is { } during) await during(); Messages.Add(message); return Confirm; }
        public Task<string?> AskNameAsync(ScanButton button) => Task.FromResult(Name);
        public Task<SaveChoice> AskSaveProblemAsync(Exception error) { OnSaveProblem?.Invoke(); return Task.FromResult(SaveChoices.Dequeue()); }
        public CloseChoice Close { get; set; }
        public Func<Task>? DuringQuestion { get; set; }
        public async Task<CloseChoice> AskCloseAsync(int pages) { if (DuringQuestion is { } during) await during(); Messages.Add($"close {pages}"); return Close; }
        public string? PickFolder(string current) => Folder;
        public void Open(string path) { }
    }

    readonly TestFolder folder = new();
    readonly FakeScanner scanner = new();
    readonly FakeDialogs dialogs = new();
    readonly ButtonStore store;
    readonly FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero));

    public MainViewModelTests()
    {
        time.SetLocalTimeZone(TimeZoneInfo.Utc);
        store = new ButtonStore(folder.File("settings"));
    }

    public void Dispose() => folder.Dispose();

    string Scans => folder.File("scans");
    string[] Saved => Directory.Exists(Scans) ? Directory.GetFiles(Scans).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal).ToArray() : [];
    ScanButton Button(string name, ButtonType type = ButtonType.Normal) => ScanButton.CreateDefault(type) with { Name = name, FileName = name, Folder = Scans };

    async Task<MainViewModel> StartAsync(params ScanButton[] buttons)
    {
        if (buttons.Length > 0) store.Save(buttons);
        var main = new MainViewModel(scanner, store, new DocumentSaver(), time, dialogs);
        await main.InitializeAsync();
        return main;
    }

    [Fact]
    public async Task Buttons_AppearInSavedOrder_AndAutoIsOff()
    {
        var main = await StartAsync(Button("B"), Button("A", ButtonType.AutoContinuous));
        Assert.Equal(["B", "A"], main.Cards.Select(c => c.Name));
        Assert.All(main.Cards, c => Assert.False(c.IsOn));
    }

    async Task PassTime(MainViewModel main, double seconds)
    {
        for (var t = 0.0; t < seconds; t += 0.5)
        {
            time.Advance(TimeSpan.FromSeconds(0.5));
            await main.TickAsync();
        }
    }

    ScanButton Group(params ScanButton[] steps) =>
        Button("set", ButtonType.Group) with { Steps = steps.Select(s => s.Id).ToList(), StartWaitSeconds = 1, FinishWaitSeconds = 5, StopWaitSeconds = 30 };

    [Fact]
    public async Task Group_ScansItsButtonsInOrder_AndShowsWhatIsNext()
    {
        var (a, b) = (Button("lrv"), Button("disclosure"));
        var main = await StartAsync(a, b, Group(a, b));
        var card = main.Cards[2];
        Assert.Contains("1. lrv", card.Details);
        await main.ToggleAutoCommand.ExecuteAsync(card);
        Assert.StartsWith("Feed lrv (1 of 2).", card.StatusText);
        Assert.Equal("Skip", card.NextText);
        scanner.Sheets = 1;
        await PassTime(main, 1);
        Assert.StartsWith("lrv (1 of 2): 1 page.", card.StatusText);
        Assert.Equal("Next document", card.NextText);
        await main.NextInGroupCommand.ExecuteAsync(null);
        Assert.Equal(["lrv.pdf"], Saved);
        Assert.StartsWith("Feed disclosure (2 of 2).", card.StatusText);
        await PassTime(main, 40);
        Assert.False(card.IsOn);
        Assert.Equal("Stopped, no paper. Not scanned: disclosure.", card.StatusText);
        Assert.False(card.CanGoNext);
        await main.ToggleAutoCommand.ExecuteAsync(card);
        Assert.StartsWith("Feed lrv", card.StatusText);
        await main.NextInGroupCommand.ExecuteAsync(null);
        scanner.Sheets = 1;
        await PassTime(main, 1);
        Assert.StartsWith("disclosure (2 of 2): 1 page. Finishes in", card.StatusText);
        Assert.False(card.CanGoNext);
        Assert.True(card.CanFinish);
        await PassTime(main, 8);
        Assert.False(card.IsOn);
        Assert.Equal("", card.StatusText);
    }

    [Fact]
    public async Task ButtonOfARunningGroup_CannotBeChanged()
    {
        var (a, b) = (Button("lrv"), Button("disclosure"));
        var main = await StartAsync(a, b, Group(a, b));
        await main.ToggleAutoCommand.ExecuteAsync(main.Cards[2]);
        await main.EditCommand.ExecuteAsync(main.Cards[0]);
        Assert.Null(main.Editor);
        Assert.Single(dialogs.Messages);
    }

    [Fact]
    public async Task DeletedButton_LeavesItsGroup_AndAnEmptyGroupIsNotTurnedOn()
    {
        var a = Button("lrv");
        var main = await StartAsync(a, Group(a));
        await main.DeleteCommand.ExecuteAsync(main.Cards[0]);
        Assert.Contains("\"set\"", dialogs.Messages[0]);
        Assert.Empty(store.Load().Buttons.Single().Steps!);
        await main.ToggleAutoCommand.ExecuteAsync(main.Cards[0]);
        Assert.False(main.Cards[0].IsOn);
        Assert.Equal(2, dialogs.Messages.Count);
    }

    [Fact]
    public async Task Click_ScansAndShowsResult()
    {
        var main = await StartAsync(Button("lrv"));
        scanner.Sheets = 2;
        await main.ScanCommand.ExecuteAsync(main.Cards[0]);
        Assert.Equal(["lrv.pdf"], Saved);
        Assert.NotNull(main.Result);
        Assert.False(main.Cards[0].IsScanning);
    }

    [Fact]
    public async Task AskName_UsesAnswer_AndCancelDoesNotScan()
    {
        var main = await StartAsync(Button("lrv") with { AskName = true });
        scanner.Sheets = 1;
        await main.ScanCommand.ExecuteAsync(main.Cards[0]);
        Assert.Equal(0, scanner.Attempts);
        dialogs.Name = "other";
        await main.ScanCommand.ExecuteAsync(main.Cards[0]);
        Assert.Equal(["other.pdf"], Saved);
    }

    [Fact]
    public async Task SecondScan_CannotStartDuringTheFirst()
    {
        var main = await StartAsync(Button("a"), Button("b"));
        scanner.Hold = new TaskCompletionSource();
        scanner.Sheets = 1;
        var first = main.ScanCommand.ExecuteAsync(main.Cards[0]);
        await main.ScanCommand.ExecuteAsync(main.Cards[1]);
        Assert.Equal(1, scanner.Attempts);
        scanner.Hold.SetResult();
        await first;
    }

    [Fact]
    public async Task NoScanner_ShowsNotConnected()
    {
        scanner.Scanners.Clear();
        var main = await StartAsync(Button("a"));
        Assert.False(main.IsConnected);
        Assert.Equal("Not connected", main.StatusText);
        await main.ScanCommand.ExecuteAsync(main.Cards[0]);
        Assert.Contains("not connected", Assert.Single(dialogs.Messages));
        Assert.Equal(0, scanner.Attempts);
    }

    [Fact]
    public async Task EmptyFeeder_AsksForPaper()
    {
        var main = await StartAsync(Button("a"));
        dialogs.OnMessage = () => Assert.False(main.Cards[0].IsScanning || main.IsScanning);
        await main.ScanCommand.ExecuteAsync(main.Cards[0]);
        Assert.Contains("Load paper", Assert.Single(dialogs.Messages));
    }

    [Fact]
    public async Task UnpluggedScanner_IsReplacedByTheRemainingOne()
    {
        scanner.Scanners.Add(new("second", "Second"));
        var main = await StartAsync(Button("a"));
        main.SelectedScanner = main.Scanners[1];
        scanner.Sheets = 1;
        await main.ScanCommand.ExecuteAsync(main.Cards[0]);
        Assert.Equal("second", scanner.LastScannerId);
        scanner.Scanners.RemoveAt(1);
        await main.RefreshScannersAsync();
        Assert.Equal("fake", main.SelectedScanner?.Id);
    }

    [Fact]
    public async Task Refresh_KeepsTheChosenScanner()
    {
        scanner.Scanners.Add(new("second", "Second"));
        var main = await StartAsync();
        main.SelectedScanner = main.Scanners[1];
        await main.RefreshScannersAsync();
        Assert.Equal("second", main.SelectedScanner?.Id);
    }

    [Fact]
    public async Task Delete_AsksFirst_AndKeepsScannedFiles()
    {
        var main = await StartAsync(Button("lrv"));
        scanner.Sheets = 1;
        await main.ScanCommand.ExecuteAsync(main.Cards[0]);
        dialogs.Confirm = false;
        await main.DeleteCommand.ExecuteAsync(main.Cards[0]);
        Assert.Single(main.Cards);
        dialogs.Confirm = true;
        await main.DeleteCommand.ExecuteAsync(main.Cards[0]);
        Assert.Empty(main.Cards);
        Assert.Empty(store.Load().Buttons);
        Assert.Equal(["lrv.pdf"], Saved);
    }

    [Fact]
    public async Task NewEditedAndDuplicatedButtons_AreStoredAtOnce()
    {
        var main = await StartAsync();
        await main.NewCommand.ExecuteAsync(null);
        main.Editor!.Name = "LRV";
        await main.SaveEditorCommand.ExecuteAsync(null);
        Assert.Null(main.Editor);
        await main.DuplicateCommand.ExecuteAsync(main.Cards[0]);
        await main.EditCommand.ExecuteAsync(main.Cards[0]);
        main.Editor!.Name = "Changed";
        await main.SaveEditorCommand.ExecuteAsync(null);
        var stored = store.Load().Buttons;
        Assert.Equal(["Changed", "LRV copy"], stored.Select(b => b.Name));
        Assert.NotEqual(stored[0].Id, stored[1].Id);
    }

    [Fact]
    public async Task OldFileOpen_CanBeSavedAsCopy()
    {
        Directory.CreateDirectory(Scans);
        File.WriteAllText(Path.Combine(Scans, "lrv.pdf"), "old");
        var main = await StartAsync(Button("lrv") with { OnExists = ExistsAction.Replace });
        scanner.Sheets = 1;
        dialogs.SaveChoices.Enqueue(SaveChoice.TryAgain);
        dialogs.SaveChoices.Enqueue(SaveChoice.SaveCopy);
        using (File.Open(Path.Combine(Scans, "lrv.pdf"), FileMode.Open, FileAccess.Read, FileShare.Read))
            await main.ScanCommand.ExecuteAsync(main.Cards[0]);
        Assert.Equal(["lrv.pdf", "lrv_1.pdf"], Saved);
    }

    [Fact]
    public async Task DiscardAfterSaveProblem_NeedsConfirmation()
    {
        var letter = "ZYXWVUT".First(c => !Directory.Exists($@"{c}:\"));
        var main = await StartAsync(Button("lrv") with { Folder = $@"{letter}:\x" });
        scanner.Sheets = 1;
        dialogs.Confirm = false;
        dialogs.Folder = Scans;
        dialogs.SaveChoices.Enqueue(SaveChoice.Discard);
        dialogs.SaveChoices.Enqueue(SaveChoice.OtherFolder);
        await main.ScanCommand.ExecuteAsync(main.Cards[0]);
        Assert.Equal(["lrv.pdf"], Saved);
    }

    async Task Wait(MainViewModel main, double seconds)
    {
        for (var t = 0.0; t < seconds; t += 0.5)
        {
            time.Advance(TimeSpan.FromSeconds(0.5));
            await main.TickAsync();
        }
    }

    [Fact]
    public async Task AutoContinuous_ShowsProgressThenTurnsOff()
    {
        var main = await StartAsync(Button("all", ButtonType.AutoContinuous));
        var card = main.Cards[0];
        scanner.Sheets = 3;
        await main.ToggleAutoCommand.ExecuteAsync(card);
        Assert.True(card.IsOn);
        await Wait(main, 2);
        Assert.Equal((3, true), (card.PageCount, card.CanFinish));
        Assert.Contains("10", card.StatusText);
        await Wait(main, 10);
        Assert.False(card.IsOn);
        Assert.Equal(["all.pdf"], Saved);
    }

    [Fact]
    public async Task AutoOn_BlocksNormalScanAndEditing()
    {
        var main = await StartAsync(Button("a"), Button("auto", ButtonType.AutoIndividual));
        await main.ToggleAutoCommand.ExecuteAsync(main.Cards[1]);
        scanner.Sheets = 1;
        await main.ScanCommand.ExecuteAsync(main.Cards[0]);
        await main.EditCommand.ExecuteAsync(main.Cards[1]);
        Assert.Equal(2, dialogs.Messages.Count);
        Assert.Equal(0, scanner.Attempts);
        Assert.Null(main.Editor);
        await main.ToggleAutoCommand.ExecuteAsync(main.Cards[1]);
        Assert.False(main.Cards[1].IsOn);
    }

    [Fact]
    public async Task AutoJam_ShowsProblemOnCard_AndResumes()
    {
        var main = await StartAsync(Button("auto", ButtonType.AutoIndividual));
        scanner.FailAfterSheets = ScannerProblem.PaperJam;
        await main.ToggleAutoCommand.ExecuteAsync(main.Cards[0]);
        await Wait(main, 2);
        Assert.True(main.Cards[0].IsPaused);
        Assert.Contains("jammed", main.Cards[0].StatusText);
        scanner.FailAfterSheets = null;
        main.ResumeAutoCommand.Execute(null);
        Assert.False(main.Cards[0].IsPaused);
    }

    [Fact]
    public async Task AutoSaveProblem_AsksOnce_AndRecovers()
    {
        var letter = "ZYXWVUT".First(c => !Directory.Exists($@"{c}:\"));
        var main = await StartAsync(Button("auto", ButtonType.AutoIndividual) with { Folder = $@"{letter}:\x" });
        dialogs.Folder = Scans;
        dialogs.SaveChoices.Enqueue(SaveChoice.OtherFolder);
        scanner.Sheets = 1;
        await main.ToggleAutoCommand.ExecuteAsync(main.Cards[0]);
        await Wait(main, 2);
        Assert.Single(Saved);
        Assert.True(main.Cards[0].IsOn);
    }

    [Theory]
    [InlineData(CloseChoice.Save, true, 1)]
    [InlineData(CloseChoice.Discard, true, 0)]
    [InlineData(CloseChoice.GoBack, false, 0)]
    public async Task Closing_WithUnsavedPages_Asks(CloseChoice choice, bool closes, int files)
    {
        var main = await StartAsync(Button("all", ButtonType.AutoContinuous));
        scanner.Sheets = 2;
        await main.ToggleAutoCommand.ExecuteAsync(main.Cards[0]);
        await Wait(main, 2);
        dialogs.Close = choice;
        dialogs.DuringQuestion = () => Wait(main, 60);
        Assert.False(main.CanCloseNow);
        Assert.Equal(closes, await main.CloseAsync());
        Assert.Equal(["close 2"], dialogs.Messages);
        Assert.Equal(files, Saved.Length);
        Assert.Equal(closes, main.CanCloseNow);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Closing_DuringANormalScan_Asks(bool stop)
    {
        var main = await StartAsync(Button("a"));
        scanner.Hold = new TaskCompletionSource();
        scanner.Sheets = 1;
        var scan = main.ScanCommand.ExecuteAsync(main.Cards[0]);
        Assert.False(main.CanCloseNow);
        dialogs.Confirm = stop;
        var close = main.CloseAsync();
        scanner.Hold.SetResult();
        Assert.Equal(stop, await close);
        await scan;
        Assert.Equal(stop ? 0 : 1, Saved.Length);
    }

    [Fact]
    public async Task Closing_DuringAnIndividualSheet_WaitsUntilItIsSaved()
    {
        var main = await StartAsync(Button("auto", ButtonType.AutoIndividual));
        await main.ToggleAutoCommand.ExecuteAsync(main.Cards[0]);
        scanner.Hold = new TaskCompletionSource();
        scanner.Sheets = 1;
        scanner.IgnoreCancel = true;
        time.Advance(TimeSpan.FromSeconds(2));
        var tick = main.TickAsync();
        var close = main.CloseAsync();
        Assert.False(close.IsCompleted);
        scanner.Hold.SetResult();
        Assert.True(await close);
        await tick;
        Assert.Single(Saved);
    }

    [Fact]
    public async Task CancelQuestion_StopsTheCountdown()
    {
        var main = await StartAsync(Button("all", ButtonType.AutoContinuous));
        scanner.Sheets = 2;
        await main.ToggleAutoCommand.ExecuteAsync(main.Cards[0]);
        await Wait(main, 2);
        dialogs.DuringQuestion = () => Wait(main, 60);
        await main.CancelAutoCommand.ExecuteAsync(null);
        Assert.Empty(Saved);
        Assert.False(main.Cards[0].IsOn);
    }

    [Fact]
    public async Task SettingsOfAButtonTurnedOnMeanwhile_CannotBeSaved()
    {
        var main = await StartAsync(Button("auto", ButtonType.AutoIndividual));
        await main.EditCommand.ExecuteAsync(main.Cards[0]);
        await main.ToggleAutoCommand.ExecuteAsync(main.Cards[0]);
        main.Editor!.Type = ButtonType.Normal;
        await main.SaveEditorCommand.ExecuteAsync(null);
        Assert.NotNull(main.Editor);
        Assert.True(main.Cards[0].IsAuto);
        await main.ToggleAutoCommand.ExecuteAsync(main.Cards[0]);
        await main.SaveEditorCommand.ExecuteAsync(null);
        Assert.False(main.Cards[0].IsAuto);
    }

    [Fact]
    public async Task UnreadableButtons_AreNeverOverwritten()
    {
        store.Save([Button("precious")]);
        var file = folder.File(@"settings\buttons.json");
        MainViewModel main;
        using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None)) main = await StartAsync();
        Assert.Contains("couldn't be read", Assert.Single(dialogs.Messages));
        await main.NewCommand.ExecuteAsync(null);
        main.Editor!.Name = "new";
        await main.SaveEditorCommand.ExecuteAsync(null);
        Assert.Equal(["precious"], store.Load().Buttons.Select(b => b.Name));
    }

    [Fact]
    public async Task ChosenFolder_IsRememberedForTheNextTry()
    {
        var letter = "ZYXWVUT".First(c => !Directory.Exists($@"{c}:\"));
        Directory.CreateDirectory(Scans);
        File.WriteAllText(Path.Combine(Scans, "lrv.pdf"), "old");
        var main = await StartAsync(Button("lrv") with { Folder = $@"{letter}:\x", OnExists = ExistsAction.Replace });
        scanner.Sheets = 1;
        dialogs.Folder = Scans;
        dialogs.SaveChoices.Enqueue(SaveChoice.OtherFolder);
        dialogs.SaveChoices.Enqueue(SaveChoice.SaveCopy);
        using (File.Open(Path.Combine(Scans, "lrv.pdf"), FileMode.Open, FileAccess.Read, FileShare.Read))
            await main.ScanCommand.ExecuteAsync(main.Cards[0]);
        Assert.Equal(["lrv.pdf", "lrv_1.pdf"], Saved);
    }

    [Fact]
    public async Task JamInANormalScan_SaysNothingWasSaved()
    {
        var main = await StartAsync(Button("a"));
        (scanner.Sheets, scanner.FailAfterSheets, scanner.SheetsBeforeFailure) = (3, ScannerProblem.PaperJam, 1);
        await main.ScanCommand.ExecuteAsync(main.Cards[0]);
        Assert.Contains("Nothing was saved", Assert.Single(dialogs.Messages));
    }

    [Fact]
    public async Task Header_ShowsScanningDuringAutoScan()
    {
        var main = await StartAsync(Button("auto", ButtonType.AutoContinuous));
        var seen = "";
        scanner.AfterSheet = () => seen = main.StatusText;
        scanner.Sheets = 1;
        await main.ToggleAutoCommand.ExecuteAsync(main.Cards[0]);
        await Wait(main, 2);
        Assert.Equal(("Scanning", "Ready"), (seen, main.StatusText));
    }
}
