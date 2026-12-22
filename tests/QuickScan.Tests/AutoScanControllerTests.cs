using Microsoft.Extensions.Time.Testing;
using PdfSharp.Pdf.IO;
using QuickScan.Core;

namespace QuickScan.Tests;

public sealed class AutoScanControllerTests : IDisposable
{
    readonly TestFolder folder = new();
    readonly FakeScanner scanner = new();
    readonly FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero));
    readonly AutoScanController auto;

    public AutoScanControllerTests()
    {
        time.SetLocalTimeZone(TimeZoneInfo.Utc);
        auto = new AutoScanController(scanner, new DocumentSaver(), time);
    }

    public void Dispose() => folder.Dispose();

    ScanButton Button(ButtonType type) => ScanButton.CreateDefault(type) with { Folder = folder.Path };
    Task TurnOn(ButtonType type) => auto.TurnOnAsync("fake", Button(type));

    async Task Wait(double seconds)
    {
        for (var t = 0.0; t < seconds; t += 0.5)
        {
            time.Advance(TimeSpan.FromSeconds(0.5));
            await auto.TickAsync();
        }
    }

    int PagesIn(string name)
    {
        using var pdf = PdfReader.Open(folder.File(name), PdfDocumentOpenMode.Import);
        return pdf.PageCount;
    }

    // Both types

    [Fact]
    public async Task TriesToScan_AtTheSetTime()
    {
        await TurnOn(ButtonType.AutoIndividual);
        await Wait(1.5);
        Assert.Equal(0, scanner.Attempts);
        await Wait(0.5);
        Assert.Equal(1, scanner.Attempts);
        await Wait(4);
        Assert.Equal(3, scanner.Attempts);
        Assert.Equal(AutoState.WaitingForPaper, auto.State);
        Assert.Empty(folder.Names());
    }

    [Theory]
    [InlineData(ScannerProblem.PaperJam)]
    [InlineData(ScannerProblem.NotConnected)]
    public async Task Problem_PausesUntilResume(ScannerProblem problem)
    {
        scanner.FailAfterSheets = problem;
        await TurnOn(ButtonType.AutoIndividual);
        await Wait(10);
        Assert.Equal((AutoState.Paused, problem, 1), (auto.State, auto.Problem, scanner.Attempts));
        scanner.FailAfterSheets = null;
        scanner.Sheets = 1;
        auto.Resume();
        await Wait(2);
        Assert.Null(auto.Problem);
        Assert.Equal(["12222026.pdf"], folder.Names());
    }

    [Fact]
    public async Task BusyScanner_IsTriedAgain()
    {
        scanner.FailAfterSheets = ScannerProblem.Busy;
        await TurnOn(ButtonType.AutoIndividual);
        await Wait(4);
        Assert.Equal((AutoState.WaitingForPaper, 2), (auto.State, scanner.Attempts));
    }

    [Fact]
    public async Task TurningOnAnother_SavesAndTurnsOffTheFirst()
    {
        scanner.Sheets = 2;
        await TurnOn(ButtonType.AutoContinuous);
        await Wait(2);
        var second = Button(ButtonType.AutoIndividual);
        await auto.TurnOnAsync("fake", second);
        Assert.Equal(second, auto.Active);
        Assert.Single(folder.Names());
    }

    [Fact]
    public async Task TicksDuringAScan_DoNotStartAnother()
    {
        scanner.Hold = new TaskCompletionSource();
        await TurnOn(ButtonType.AutoIndividual);
        time.Advance(TimeSpan.FromSeconds(2));
        var first = auto.TickAsync();
        await Wait(6);
        Assert.Equal(1, scanner.Attempts);
        scanner.Hold.SetResult();
        await first;
    }

    [Theory]
    [InlineData(ButtonType.AutoContinuous)]
    [InlineData(ButtonType.AutoIndividual)]
    public async Task FullDisk_PausesInsteadOfTryingForever(ButtonType type)
    {
        scanner.Crash = new IOException("disk full");
        await TurnOn(type);
        await Wait(10);
        Assert.Equal((AutoState.Paused, ScannerProblem.CannotStore, 1), (auto.State, auto.Problem, scanner.Attempts));
    }

    [Fact]
    public async Task Held_SavesNothing_AndRestartsTheCountdownAfterwards()
    {
        scanner.Sheets = 1;
        await auto.TurnOnAsync("fake", Named);
        await Wait(10);
        auto.Held = true;
        await Wait(30);
        Assert.Empty(folder.Names());
        auto.Held = false;
        await Wait(9.5);
        Assert.Empty(folder.Names());
        await Wait(0.5);
        Assert.Single(folder.Names());
    }

    [Fact]
    public async Task CancelDuringTheLastPaperCheck_SavesNothing()
    {
        scanner.Sheets = 1;
        await auto.TurnOnAsync("fake", Named with { StartWaitSeconds = 30, FinishWaitSeconds = 3 });
        await Wait(30);
        time.Advance(TimeSpan.FromSeconds(3));
        scanner.Hold = new TaskCompletionSource();
        var tick = auto.TickAsync();
        var cancel = auto.CancelAsync();
        scanner.Hold.SetResult();
        await Task.WhenAll(tick, cancel);
        Assert.Empty(folder.Names());
        Assert.Equal(AutoState.Off, auto.State);
    }

    // Continuous

    ScanButton Named => Button(ButtonType.AutoContinuous) with { FileName = "lrv", InsertDate = true };

    [Fact]
    public async Task Continuous_TwentySheets_SaveAsOneDocumentAfterTheWait()
    {
        scanner.Sheets = 20;
        await auto.TurnOnAsync("fake", Named);
        await Wait(2);
        Assert.Equal((AutoState.FinishCountdown, 20, 10), (auto.State, auto.PageCount, auto.SecondsLeft));
        await Wait(9.5);
        Assert.Empty(folder.Names());
        await Wait(0.5);
        Assert.Equal(20, PagesIn("lrv_12222026.pdf"));
        Assert.Equal(AutoState.Off, auto.State);
        Assert.All(scanner.WorkFolders, f => Assert.False(Directory.Exists(f)));
    }

    [Fact]
    public async Task Continuous_MorePaper_JoinsAndRestartsTheWait()
    {
        scanner.Sheets = 2;
        await auto.TurnOnAsync("fake", Named);
        await Wait(8);
        scanner.Sheets = 3;
        await Wait(2);
        Assert.Equal((5, 10), (auto.PageCount, auto.SecondsLeft));
        await Wait(10);
        Assert.Equal(5, PagesIn("lrv_12222026.pdf"));
    }

    [Fact]
    public async Task Continuous_PaperLoadedAtTheLastMoment_IsIncluded()
    {
        scanner.Sheets = 1;
        await auto.TurnOnAsync("fake", Named with { StartWaitSeconds = 30, FinishWaitSeconds = 3 });
        await Wait(30);
        scanner.Sheets = 1;
        await Wait(3);
        Assert.Equal((AutoState.FinishCountdown, 2), (auto.State, auto.PageCount));
        await Wait(3);
        Assert.Equal(2, PagesIn("lrv_12222026.pdf"));
    }

    [Fact]
    public async Task Continuous_WithNoPagesYet_KeepsWaiting()
    {
        await auto.TurnOnAsync("fake", Named);
        await Wait(60);
        Assert.Equal(AutoState.WaitingForPaper, auto.State);
    }

    [Fact]
    public async Task Continuous_Finish_SavesAtOnce()
    {
        scanner.Sheets = 2;
        await auto.TurnOnAsync("fake", Named);
        await Wait(2);
        await auto.FinishAsync();
        Assert.Equal(2, PagesIn("lrv_12222026.pdf"));
        Assert.Equal(AutoState.Off, auto.State);
    }

    [Fact]
    public async Task Continuous_FinishWithoutPages_OnlyTurnsOff()
    {
        await auto.TurnOnAsync("fake", Named);
        await auto.FinishAsync();
        Assert.Equal(AutoState.Off, auto.State);
        Assert.Empty(folder.Names());
    }

    [Fact]
    public async Task Continuous_JamThenFinish_SavesScannedPages()
    {
        (scanner.Sheets, scanner.FailAfterSheets, scanner.SheetsBeforeFailure) = (8, ScannerProblem.PaperJam, 5);
        await auto.TurnOnAsync("fake", Named);
        await Wait(2);
        Assert.Equal((AutoState.Paused, 5), (auto.State, auto.PageCount));
        await auto.FinishAsync();
        Assert.Equal(5, PagesIn("lrv_12222026.pdf"));
    }

    [Fact]
    public async Task Continuous_Cancel_SavesNothing()
    {
        scanner.Sheets = 2;
        await auto.TurnOnAsync("fake", Named);
        await Wait(2);
        await auto.CancelAsync();
        Assert.Equal((AutoState.Off, 0), (auto.State, auto.PageCount));
        Assert.Empty(folder.Names());
        Assert.All(scanner.WorkFolders, f => Assert.False(Directory.Exists(f)));
    }

    [Fact]
    public async Task Continuous_PastMidnight_UsesDateOfFirstPage()
    {
        time.SetUtcNow(new DateTimeOffset(2026, 12, 22, 23, 59, 55, TimeSpan.Zero));
        scanner.Sheets = 1;
        await auto.TurnOnAsync("fake", Named);
        await Wait(12);
        Assert.Equal(["lrv_12222026.pdf"], folder.Names());
    }

    [Fact]
    public async Task Continuous_OldFileOpen_PausesAndCanBeSavedAsCopy()
    {
        folder.Touch("lrv_12222026.pdf");
        scanner.Sheets = 2;
        await auto.TurnOnAsync("fake", Named with { OnExists = ExistsAction.Replace });
        await Wait(2);
        using (File.Open(folder.File("lrv_12222026.pdf"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            await auto.FinishAsync();
            Assert.Equal(AutoState.Paused, auto.State);
            Assert.IsType<TargetInUseException>(auto.SaveError);
            await auto.RetrySaveAsync(null, asCopy: true);
        }
        Assert.Equal(2, PagesIn("lrv_12222026_1.pdf"));
        Assert.Equal((AutoState.Off, null), (auto.State, auto.SaveError));
    }

    // Individual

    [Fact]
    public async Task Individual_EachSheetIsItsOwnFile()
    {
        var saved = 0;
        auto.Saved += _ => saved++;
        scanner.Sheets = 3;
        await TurnOn(ButtonType.AutoIndividual);
        await Wait(2);
        Assert.Equal(["12222026-1.pdf", "12222026-2.pdf", "12222026.pdf"], folder.Names());
        Assert.Equal((AutoState.WaitingForPaper, 3, 3), (auto.State, auto.PageCount, saved));
        Assert.All(scanner.WorkFolders, f => Assert.False(Directory.Exists(f)));
    }

    [Fact]
    public async Task Individual_TwoSided_KeepsBothSidesTogether()
    {
        scanner.Sheets = 2;
        var button = Button(ButtonType.AutoIndividual);
        await auto.TurnOnAsync("fake", button with { Scan = button.Scan with { TwoSided = true } });
        await Wait(2);
        Assert.Equal((2, 2), (PagesIn("12222026.pdf"), PagesIn("12222026-1.pdf")));
        Assert.Equal(2, folder.Names().Length);
    }

    [Fact]
    public async Task Individual_NeverReplaces_AndContinuesNumbering()
    {
        folder.Touch("12222026.pdf", "12222026-2.pdf");
        scanner.Sheets = 1;
        await auto.TurnOnAsync("fake", Button(ButtonType.AutoIndividual) with { OnExists = ExistsAction.Replace });
        await Wait(2);
        Assert.Equal(["12222026-2.pdf", "12222026-3.pdf", "12222026.pdf"], folder.Names());
        Assert.Equal("old 12222026.pdf", File.ReadAllText(folder.File("12222026.pdf")));
    }

    [Fact]
    public async Task Individual_Jam_KeepsFinishedSheets()
    {
        (scanner.Sheets, scanner.FailAfterSheets, scanner.SheetsBeforeFailure) = (5, ScannerProblem.PaperJam, 2);
        await TurnOn(ButtonType.AutoIndividual);
        await Wait(2);
        Assert.Equal(["12222026-1.pdf", "12222026.pdf"], folder.Names());
        Assert.Equal(AutoState.Paused, auto.State);
    }

    [Fact]
    public async Task Individual_MissingFolder_KeepsTheSheetAndUsesTheNewFolder()
    {
        var letter = "ZYXWVUT".First(c => !Directory.Exists($@"{c}:\"));
        scanner.Sheets = 1;
        await auto.TurnOnAsync("fake", Button(ButtonType.AutoIndividual) with { Folder = $@"{letter}:\x" });
        await Wait(2);
        Assert.IsType<FolderUnavailableException>(auto.SaveError);
        await auto.RetrySaveAsync(folder.Path, asCopy: false);
        scanner.Sheets = 1;
        await Wait(2);
        Assert.Equal(["12222026-1.pdf", "12222026.pdf"], folder.Names());
    }
}
