using Microsoft.Extensions.Time.Testing;
using QuickScan.App.ViewModels;
using QuickScan.Core;

namespace QuickScan.Tests;

public sealed class TutorialTests : IDisposable
{
    readonly TestFolder folder = new();
    public void Dispose() => folder.Dispose();
    TutorialViewModel Open() => new(folder.File("settings"));

    [Fact]
    public void ShowsByItselfOnlyOnce()
    {
        var tutorial = Open();
        Assert.False(tutorial.IsOpen);
        tutorial.StartIfNew();
        Assert.True(tutorial.IsOpen);
        tutorial.CloseCommand.Execute(null);
        tutorial.StartIfNew();
        Assert.False(tutorial.IsOpen);
        var nextTime = Open();
        nextTime.StartIfNew();
        Assert.False(nextTime.IsOpen);
        nextTime.StartCommand.Execute(null);
        Assert.True(nextTime.IsOpen);
    }

    [Fact]
    public void GoesThroughEveryStep_ThenCloses()
    {
        var tutorial = Open();
        tutorial.StartCommand.Execute(null);
        Assert.False(tutorial.CanGoBack);
        var titles = new List<string> { tutorial.Title };
        while (!tutorial.IsLast)
        {
            tutorial.NextCommand.Execute(null);
            titles.Add(tutorial.Title);
        }
        Assert.Equal(tutorial.StepCount, titles.Distinct().Count());
        Assert.Equal(("Done", $"{titles.Count} of {titles.Count}"), (tutorial.NextText, tutorial.Progress));
        tutorial.BackCommand.Execute(null);
        Assert.Equal((titles[^2], "Next"), (tutorial.Title, tutorial.NextText));
        tutorial.NextCommand.Execute(null);
        tutorial.NextCommand.Execute(null);
        Assert.False(tutorial.IsOpen);
        tutorial.StartCommand.Execute(null);
        Assert.Equal(titles[0], tutorial.Title);
    }

    static void GoTo(TutorialViewModel tutorial, TutorialTarget target)
    {
        while (tutorial.Target != target) tutorial.NextCommand.Execute(null);
    }

    MainViewModel Main() => new(new FakeScanner(), new ButtonStore(folder.File("settings")), new DocumentSaver(), new FakeTimeProvider(), null!) { Tutorial = Open() };

    [Fact]
    public void SettingsStep_ShowsAnExample_ThatIsNeverSaved()
    {
        var main = Main();
        main.Tutorial!.StartCommand.Execute(null);
        GoTo(main.Tutorial, TutorialTarget.Settings);
        Assert.NotNull(main.Editor);
        main.Tutorial.NextCommand.Execute(null);
        Assert.Null(main.Editor);
        main.Tutorial.BackCommand.Execute(null);
        Assert.NotNull(main.Editor);
        main.Tutorial.CloseCommand.Execute(null);
        Assert.Null(main.Editor);
        Assert.Empty(main.Cards);
    }

    [Fact]
    public async Task SettingsTheUserHasOpen_StayOpen()
    {
        var main = Main();
        await main.NewCommand.ExecuteAsync(null);
        var mine = main.Editor;
        main.Tutorial!.StartCommand.Execute(null);
        GoTo(main.Tutorial, TutorialTarget.Settings);
        main.Tutorial.CloseCommand.Execute(null);
        Assert.Same(mine, main.Editor);
    }
}
