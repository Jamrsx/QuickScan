using QuickScan.Core;

namespace QuickScan.Tests;

public sealed class ButtonStoreTests : IDisposable
{
    readonly TestFolder folder = new();
    public void Dispose() => folder.Dispose();

    static ScanButton[] ThreeButtons() =>
        Enum.GetValues<ButtonType>().Select(t => ScanButton.CreateDefault(t) with { Name = t.ToString(), StartWaitSeconds = 5 }).ToArray();

    [Fact]
    public void Defaults_MatchDesign()
    {
        var b = ScanButton.CreateDefault(ButtonType.Normal);
        Assert.Equal(new ScanSettings(300, ColorMode.Color, PaperSize.A4, false, 0, 0), b.Scan);
        Assert.Equal((FileType.Pdf, ExistsAction.KeepBoth, false, 2, 10), (b.FileType, b.OnExists, b.InsertDate, b.StartWaitSeconds, b.FinishWaitSeconds));
        Assert.EndsWith(@"\Scans", b.Folder);
        Assert.True(ScanButton.CreateDefault(ButtonType.AutoIndividual).InsertDate);
    }

    [Fact]
    public void SavedButtons_SurviveRestart()
    {
        var buttons = ThreeButtons();
        new ButtonStore(folder.File("QuickScan")).Save(buttons);
        var loaded = new ButtonStore(folder.File("QuickScan")).Load();
        Assert.Equal(buttons, loaded.Buttons);
        Assert.False(loaded.UsedBackup);
    }

    [Fact]
    public void FirstStart_ReturnsNoButtons()
    {
        var loaded = new ButtonStore(folder.File("none")).Load();
        Assert.Empty(loaded.Buttons);
        Assert.False(loaded.UsedBackup);
    }

    [Theory]
    [InlineData("{ broken")]
    [InlineData("null")]
    public void DamagedFile_LoadsBackup(string damage)
    {
        var store = new ButtonStore(folder.Path);
        var buttons = ThreeButtons();
        store.Save(buttons);
        store.Save(buttons);
        File.WriteAllText(folder.File("buttons.json"), damage);
        var loaded = store.Load();
        Assert.True(loaded.UsedBackup);
        Assert.Equal(buttons, loaded.Buttons);
    }

    [Fact]
    public void BothFilesDamaged_KeepsThemAndReturnsEmpty()
    {
        File.WriteAllText(folder.File("buttons.json"), "{ a");
        File.WriteAllText(folder.File("buttons.backup.json"), "{ b");
        Assert.Empty(new ButtonStore(folder.Path).Load().Buttons);
        Assert.Equal("{ a", File.ReadAllText(folder.File("buttons.json.damaged")));
        Assert.Equal("{ b", File.ReadAllText(folder.File("buttons.backup.json.damaged")));
    }

    [Fact]
    public void AfterUsingTheBackup_TheMainFileIsWhole()
    {
        var store = new ButtonStore(folder.Path);
        store.Save(ThreeButtons());
        store.Save(ThreeButtons());
        File.WriteAllText(folder.File("buttons.json"), "{ broken");
        Assert.True(store.Load().UsedBackup);
        Assert.False(store.Load().UsedBackup);
        Assert.Equal(Enum.GetValues<ButtonType>().Length, store.Load().Buttons.Count);
    }

    [Fact]
    public void BrieflyLockedFile_IsReadOnceItIsFree()
    {
        var store = new ButtonStore(folder.Path);
        store.Save(ThreeButtons());
        using var locked = File.Open(folder.File("buttons.json"), FileMode.Open, FileAccess.Read, FileShare.None);
        var waits = 0;
        // Free the file while the store waits, so the test doesn't depend on how fast the PC is.
        var waiting = new ButtonStore(folder.Path, _ => { if (++waits == 2) locked.Dispose(); });
        Assert.Equal(Enum.GetValues<ButtonType>().Length, waiting.Load().Buttons.Count);
        Assert.Equal(2, waits);
    }
}
