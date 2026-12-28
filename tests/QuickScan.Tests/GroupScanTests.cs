using Microsoft.Extensions.Time.Testing;
using QuickScan.Core;

namespace QuickScan.Tests;

/// <summary>A group: several buttons scanned in order, one document at a time.</summary>
public sealed class GroupScanTests : IDisposable
{
    readonly TestFolder folder = new();
    readonly FakeScanner scanner = new();
    readonly FakeTimeProvider time = new(new DateTimeOffset(2026, 12, 28, 9, 0, 0, TimeSpan.Zero));
    readonly AutoScanController auto;
    IEnumerable<string> Missing => auto.StoppedEarly?.Missing.Select(s => s.Name) ?? [];

    public GroupScanTests()
    {
        time.SetLocalTimeZone(TimeZoneInfo.Utc);
        auto = new AutoScanController(scanner, new DocumentSaver(), time);
    }

    public void Dispose() => folder.Dispose();

    ScanButton Step(string name, FileType type = FileType.Pdf) => ScanButton.CreateDefault(ButtonType.Normal) with
        { Name = name, FileName = name, Folder = folder.File(name), FileType = type, OnExists = ExistsAction.Replace };

    Task TurnOn(params ScanButton[] steps) => auto.TurnOnAsync("fake",
        ScanButton.CreateDefault(ButtonType.Group) with { Name = "Set", StartWaitSeconds = 1, FinishWaitSeconds = 5, StopWaitSeconds = 30 }, steps);

    async Task Wait(double seconds)
    {
        for (var t = 0.0; t < seconds; t += 0.5)
        {
            time.Advance(TimeSpan.FromSeconds(0.5));
            await auto.TickAsync();
        }
    }

    async Task Feed(int sheets)
    {
        scanner.Sheets = sheets;
        await Wait(8);
    }

    string[] Files(string step) => Directory.Exists(folder.File(step)) ? Directory.GetFiles(folder.File(step)).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal).ToArray() : [];

    [Fact]
    public async Task Documents_AreSavedInOrder_WithTheirOwnSettings_ThenItStops()
    {
        ScanButton[] steps = [Step("a"), Step("b", FileType.Tiff), Step("c", FileType.Jpeg) with { OnExists = ExistsAction.KeepBoth }];
        await TurnOn(steps);
        await Feed(2);
        Assert.Equal((1, "b", 0), (auto.Step, auto.Current!.Name, auto.PageCount));
        await Feed(1);
        await Feed(1);
        Assert.Equal((AutoState.Off, null), (auto.State, auto.Active));
        Assert.Empty(Missing);
        await TurnOn(steps);
        for (var i = 0; i < 3; i++) await Feed(1);
        Assert.Equal(["a.pdf"], Files("a"));
        Assert.Equal(["b.tif"], Files("b").Select(f => f.Replace(".tiff", ".tif")));
        Assert.Equal(["c.jpg", "c_1.jpg"], Files("c"));
    }

    [Fact]
    public async Task WithoutPaper_ItStops_AndTellsWhatIsMissing()
    {
        await TurnOn(Step("a"), Step("b"), Step("c"));
        await Feed(1);
        await Wait(20);
        Assert.Equal(AutoState.WaitingForPaper, auto.State);
        await Wait(12);
        Assert.Equal((AutoState.Off, null), (auto.State, auto.Active));
        Assert.Equal(["b", "c"], Missing);
    }

    [Fact]
    public async Task SkippingTheLastDocument_StopsTheGroup()
    {
        await TurnOn(Step("a"), Step("b"));
        await Feed(1);
        await auto.NextAsync();
        Assert.Equal(AutoState.Off, auto.State);
        Assert.Empty(Missing);
    }

    [Fact]
    public async Task Next_SavesAtOnce_AndWithoutPagesItSkips()
    {
        await TurnOn(Step("a"), Step("b"), Step("c"));
        scanner.Sheets = 1;
        await Wait(1);
        await auto.NextAsync();
        Assert.Equal((1, AutoState.WaitingForPaper), (auto.Step, auto.State));
        Assert.Equal(["a.pdf"], Files("a"));
        await auto.NextAsync();
        await Feed(1);
        Assert.Empty(Files("b"));
        Assert.Equal(["c.pdf"], Files("c"));
    }

    [Fact]
    public async Task TurningOff_SavesTheOpenDocument_AndStaysOff()
    {
        await TurnOn(Step("a"), Step("b"));
        scanner.Sheets = 1;
        await Wait(1);
        await auto.TurnOffAsync();
        Assert.Equal(AutoState.Off, auto.State);
        Assert.Equal(["a.pdf"], Files("a"));
        Assert.Empty(Missing);
    }

    [Fact]
    public async Task Cancel_LosesOnlyTheOpenDocument()
    {
        await TurnOn(Step("a"), Step("b"));
        await Feed(1);
        scanner.Sheets = 1;
        await Wait(1);
        await auto.CancelAsync();
        Assert.Equal(["a.pdf"], Files("a"));
        Assert.Empty(Files("b"));
        Assert.Equal(AutoState.Off, auto.State);
    }

    [Fact]
    public async Task IndividualButton_SavesEverySheet_ThenTheNextButtonFollows()
    {
        await TurnOn(Step("a") with { Type = ButtonType.AutoIndividual }, Step("b"));
        await Feed(3);
        Assert.Equal(3, Files("a").Length);
        Assert.Equal("b", auto.Current!.Name);
        await Feed(1);
        Assert.Equal(["b.pdf"], Files("b"));
    }

    [Fact]
    public async Task FailedSave_StaysOnTheDocument_AndContinuesAfterwards()
    {
        File.WriteAllText(folder.File("a"), "a file where the folder should be");
        await TurnOn(Step("a"), Step("b"));
        await Feed(1);
        Assert.Equal((AutoState.Paused, 0), (auto.State, auto.Step));
        Assert.NotNull(auto.SaveError);
        await auto.RetrySaveAsync(folder.File("other"), false);
        Assert.Equal((AutoState.WaitingForPaper, 1), (auto.State, auto.Step));
        Assert.Equal(["a.pdf"], Files("other"));
        await Feed(1);
        Assert.Equal(["b.pdf"], Files("b"));
    }

    [Fact]
    public async Task Jam_KeepsTheDocument_AndContinuesOnTheSameOne()
    {
        await TurnOn(Step("a"), Step("b"));
        (scanner.Sheets, scanner.FailAfterSheets, scanner.SheetsBeforeFailure) = (2, ScannerProblem.PaperJam, 1);
        await Wait(60);
        Assert.Equal((AutoState.Paused, 0, 1), (auto.State, auto.Step, auto.PageCount));
        scanner.FailAfterSheets = null;
        auto.Resume();
        await Wait(8);
        Assert.Equal((1, "b"), (auto.Step, auto.Current!.Name));
        Assert.Single(Files("a"));
    }

    [Fact]
    public async Task Held_DoesNotStop()
    {
        await TurnOn(Step("a"), Step("b"));
        auto.Held = true;
        await Wait(60);
        auto.Held = false;
        await Wait(20);
        Assert.Equal(AutoState.WaitingForPaper, auto.State);
    }
}
