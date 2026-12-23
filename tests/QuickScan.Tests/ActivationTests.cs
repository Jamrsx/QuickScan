using QuickScan.App.ViewModels;
using QuickScan.Core;

namespace QuickScan.Tests;

public sealed class ActivationTests : IDisposable
{
    // Made for these tests only. The app's own key must never be written in this public repository.
    const string TestKey = "Right-Key1", Salt = "cXVpY2tzY2FuLXRlc3RzIQ==", Hash = "8md8aIAb15hbRqL9lPN8nCz+fqLh2J4bn5SRTm7nXNk=";
    readonly TestFolder folder = new();
    public void Dispose() => folder.Dispose();
    Activation Open(string hash = Hash) => new(folder.File("settings"), Salt, hash);

    [Fact]
    public void RightKey_IsAskedForOnlyOnce()
    {
        Assert.False(Open().IsActivated());
        Assert.True(Open().Activate(TestKey));
        Assert.True(Open().IsActivated());
    }

    [Theory]
    [InlineData("")]
    [InlineData("wrong")]
    [InlineData("right-key1")]
    public void WrongKey_DoesNotActivate(string key)
    {
        Assert.False(Open().Activate(key));
        Assert.False(Open().IsActivated());
    }

    [Fact]
    public void SpacesAroundAPastedKey_AreIgnored() => Assert.True(Open().Activate($" {TestKey}\n"));

    [Fact]
    public void SavedFile_DoesNotShowTheKey_AndADamagedOneAsksAgain()
    {
        Open().Activate(TestKey);
        var file = Assert.Single(Directory.GetFiles(folder.File("settings")));
        Assert.DoesNotContain(TestKey, File.ReadAllText(file));
        File.WriteAllText(file, "damaged");
        Assert.False(Open().IsActivated());
    }

    [Fact]
    public void ChangingTheAppsKey_AsksAgain()
    {
        Open().Activate(TestKey);
        Assert.False(Open(Convert.ToBase64String(new byte[32])).IsActivated());
    }

    [Fact]
    public async Task Screen_ShowsAnErrorUntilTheKeyIsRight()
    {
        var screen = new ActivationViewModel(Open());
        await screen.CheckAsync();
        Assert.Equal((false, null), (screen.IsActivated, screen.Error));
        screen.Key = "wrong";
        await screen.ActivateCommand.ExecuteAsync(null);
        Assert.False(screen.IsActivated);
        Assert.NotNull(screen.Error);
        screen.Key = TestKey;
        Assert.Null(screen.Error);
        await screen.ActivateCommand.ExecuteAsync(null);
        Assert.True(screen.IsActivated);
        var next = new ActivationViewModel(Open());
        await next.CheckAsync();
        Assert.True(next.IsActivated);
    }
}
