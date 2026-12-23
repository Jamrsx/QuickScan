using QuickScan.App.ViewModels;

namespace QuickScan.Tests;

public sealed class ThemeTests : IDisposable
{
    readonly TestFolder folder = new();
    bool dark = true;
    public void Dispose() => folder.Dispose();
    ThemeViewModel Open() => new(folder.File("settings"), () => dark, value => dark = value);

    [Fact]
    public void WithoutAChoice_WindowsDecides() => Assert.Null(Open().Chosen);

    [Fact]
    public void Switching_ChangesTheLook_AndIsRemembered()
    {
        var theme = Open();
        Assert.Equal("Switch to light mode", theme.SwitchText);
        theme.SwitchCommand.Execute(null);
        Assert.Equal((false, "Switch to dark mode"), (dark, theme.SwitchText));
        Assert.False(Open().Chosen);
        theme.SwitchCommand.Execute(null);
        Assert.True(dark);
        Assert.True(Open().Chosen);
    }

    [Fact]
    public void DamagedFile_MeansNoChoice()
    {
        Open().SwitchCommand.Execute(null);
        File.WriteAllText(Assert.Single(Directory.GetFiles(folder.File("settings"))), "???");
        Assert.Null(Open().Chosen);
    }
}
