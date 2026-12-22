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
}
