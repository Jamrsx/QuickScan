using Microsoft.Extensions.Time.Testing;
using QuickScan.App.ViewModels;
using QuickScan.Core;

namespace QuickScan.Tests;

public class ButtonEditorViewModelTests
{
    static readonly FakeTimeProvider Time = new(new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero));

    static ButtonEditorViewModel New(ScanButton? button = null, bool isNew = true, params ScanButton[] others) =>
        new(button ?? ScanButton.CreateDefault(ButtonType.Normal), isNew, others, new ScannerCapabilities([100, 200, 300, 1200], true), Time);

    [Theory]
    [InlineData("CCF", true, "CCF_12222026.pdf")]
    [InlineData("", true, "12222026.pdf")]
    [InlineData("CCF", false, "CCF.pdf")]
    public void Preview_ShowsFinalName(string fileName, bool date, string expected)
    {
        var editor = New();
        editor.FileName = fileName;
        editor.InsertDate = date;
        Assert.Equal(expected, editor.Preview);
    }

    [Fact]
    public void FileName_FollowsButtonNameUntilEdited()
    {
        var editor = New();
        editor.Name = "LRV";
        Assert.Equal("LRV", editor.FileName);
        editor.FileName = "mine";
        editor.Name = "LRV 2";
        Assert.Equal("mine", editor.FileName);
    }

    [Fact]
    public void SavedButton_KeepsItsFileNameWhenRenamed()
    {
        var editor = New(ScanButton.CreateDefault(ButtonType.Normal) with { Name = "A", FileName = "A" }, isNew: false);
        editor.Name = "B";
        Assert.Equal("A", editor.FileName);
    }

    [Fact]
    public void CanSave_NeedsValidNames()
    {
        var editor = New();
        Assert.False(editor.CanSave);
        editor.Name = "LRV";
        Assert.True(editor.CanSave);
        editor.FileName = "a/b";
        Assert.False(editor.CanSave);
        Assert.NotNull(editor.FileNameError);
        editor.FileName = "ok";
        editor.Folder = "";
        Assert.False(editor.CanSave);
    }

    [Fact]
    public void AutoContinuous_OffersOnlyMultiPageTypes()
    {
        var editor = New();
        editor.FileType = FileType.Jpeg;
        editor.Type = ButtonType.AutoContinuous;
        Assert.Equal([FileType.Pdf, FileType.Tiff], editor.FileTypes.Select(o => o.Value));
        Assert.Equal(FileType.Pdf, editor.FileType);
    }

    [Fact]
    public void AutoIndividual_StartsWithDateNameAndNeverReplaces()
    {
        var editor = New();
        editor.Name = "Bulk";
        editor.Type = ButtonType.AutoIndividual;
        Assert.Equal("12222026.pdf", editor.Preview);
        Assert.False(editor.ShowExistsChoice);
        Assert.Equal(ExistsAction.KeepBoth, editor.ToButton().OnExists);
        editor.Type = ButtonType.Normal;
        Assert.Equal("Bulk.pdf", editor.Preview);
    }

    [Theory]
    [InlineData(ButtonType.Normal, true, false, false)]
    [InlineData(ButtonType.AutoContinuous, false, true, true)]
    [InlineData(ButtonType.AutoIndividual, false, true, false)]
    public void Settings_ShowOnlyWhereTheyApply(ButtonType type, bool askName, bool startWait, bool finishWait)
    {
        var editor = New();
        editor.Type = type;
        Assert.Equal((askName, startWait, finishWait), (editor.ShowAskName, editor.ShowStartWait, editor.ShowFinishWait));
    }

    [Fact]
    public void Waits_AreLimited()
    {
        var editor = New();
        (editor.StartWait, editor.FinishWait) = (0, 500);
        Assert.Equal((1, 120), (editor.ToButton().StartWaitSeconds, editor.ToButton().FinishWaitSeconds));
        (editor.StartWait, editor.FinishWait) = (99, 1);
        Assert.Equal((30, 3), (editor.ToButton().StartWaitSeconds, editor.ToButton().FinishWaitSeconds));
    }

    [Fact]
    public void Resolutions_AreThoseTheScannerHas_Without1200() =>
        Assert.Equal([100, 200, 300], New().Resolutions.Select(o => o.Value));

    [Theory]
    [InlineData(ExistsAction.Replace, ExistsAction.KeepBoth, "lrv", true)]
    [InlineData(ExistsAction.KeepBoth, ExistsAction.Replace, "LRV", true)]
    [InlineData(ExistsAction.KeepBoth, ExistsAction.KeepBoth, "lrv", false)]
    [InlineData(ExistsAction.Replace, ExistsAction.Replace, "other", false)]
    public void ConflictWarning_WhenAnotherButtonSharesAReplacedFile(ExistsAction mine, ExistsAction theirs, string fileName, bool warns)
    {
        var other = ScanButton.CreateDefault(ButtonType.Normal) with { Name = "Other", FileName = "lrv", Folder = @"C:\Scans\", OnExists = theirs };
        var editor = New(ScanButton.CreateDefault(ButtonType.Normal) with { Name = "X", FileName = fileName, Folder = @"c:\scans", OnExists = mine }, false, other);
        Assert.Equal(warns, editor.ConflictWarning is not null);
    }

    [Fact]
    public void Group_HoldsOtherButtonsInTheUsersOrder()
    {
        var (a, b, c) = (Named("a"), Named("b"), Named("c"));
        var otherGroup = ScanButton.CreateDefault(ButtonType.Group) with { Name = "g" };
        var editor = New(null, true, a, b, c, otherGroup);
        editor.Type = ButtonType.Group;
        editor.Name = "Loan set";
        Assert.Equal([a, b, c], editor.AddableButtons);
        editor.AddStepCommand.Execute(a);
        Assert.False(editor.CanSave);
        editor.AddStepCommand.Execute(b);
        editor.AddStepCommand.Execute(c);
        Assert.True(editor.CanSave);
        editor.MoveStepUpCommand.Execute(editor.GroupSteps[2]);
        editor.MoveStepUpCommand.Execute(editor.GroupSteps[0]);
        Assert.Equal(["1 a", "2 c", "3 b"], editor.GroupSteps.Select(s => $"{s.Number} {s.Name}"));
        editor.RemoveStepCommand.Execute(editor.GroupSteps[0]);
        editor.MoveStepDownCommand.Execute(editor.GroupSteps[0]);
        var saved = editor.ToButton();
        Assert.Equal([b.Id, c.Id], saved.Steps!);
        Assert.Equal(["b", "c"], New(saved, false, a, b, c).GroupSteps.Select(s => s.Name));
        Assert.Equal(["c"], New(saved, false, a, c).GroupSteps.Select(s => s.Name));
    }

    [Fact]
    public void Group_WarnsAboutButtonsThatReplaceTheirFile()
    {
        var (a, b) = (Named("a"), Named("b") with { OnExists = ExistsAction.Replace });
        var editor = New(ScanButton.CreateDefault(ButtonType.Group) with { Name = "g", Steps = [a.Id] }, false, a, b);
        Assert.Null(editor.GroupWarning);
        editor.AddStepCommand.Execute(b);
        Assert.Contains("\"b\"", editor.GroupWarning);
    }

    static ScanButton Named(string name) => ScanButton.CreateDefault(ButtonType.Normal) with { Name = name, FileName = name };

    [Fact]
    public void ToButton_KeepsIdAndAllValues()
    {
        var button = ScanButton.CreateDefault(ButtonType.AutoContinuous) with
        {
            Name = "N", FileName = "F", InsertDate = true, FileType = FileType.Tiff, Folder = @"C:\x", OnExists = ExistsAction.Replace,
            ColorKey = "Green", IconKey = "Folder", StartWaitSeconds = 4, FinishWaitSeconds = 20,
            Scan = new ScanSettings(200, ColorMode.Grayscale, PaperSize.Legal, true, 5, -5),
        };
        Assert.Equal(button, New(button, false).ToButton());
    }
}
