using CommunityToolkit.Mvvm.ComponentModel;
using QuickScan.Core;

namespace QuickScan.App.ViewModels;

public partial class ButtonCardViewModel(ScanButton button) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Name), nameof(Details), nameof(IsAuto), nameof(IsNormal), nameof(IsGroup), nameof(ColorKey), nameof(IconKey))]
    public partial ScanButton Button { get; set; } = button;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsActive))]
    public partial bool IsScanning { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsActive))]
    public partial bool IsOn { get; set; }

    [ObservableProperty] public partial bool IsPaused { get; set; }
    [ObservableProperty] public partial bool CanFinish { get; set; }
    [ObservableProperty] public partial bool CanGoNext { get; set; }
    [ObservableProperty] public partial string NextText { get; set; } = "";
    /// <summary>For a group, the names of its buttons in order.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Details))]
    public partial IReadOnlyList<string> StepNames { get; set; } = [];

    [ObservableProperty] public partial int PageCount { get; set; }
    [ObservableProperty] public partial string StatusText { get; set; } = "";

    public string Name => Button.Name;
    public bool IsAuto => Button.Type != ButtonType.Normal;
    public bool IsNormal => !IsAuto;
    public bool IsGroup => Button.Type == ButtonType.Group;
    public bool IsActive => IsScanning || IsOn;
    public string ColorKey => Button.ColorKey;
    public string IconKey => Button.IconKey;

    public string Details
    {
        get
        {
            if (IsGroup) return StepNames.Count == 0 ? "Group without buttons" : "In order: " + string.Join("  ", StepNames.Select((name, i) => $"{i + 1}. {name}"));
            var type = Button.Type switch
            {
                ButtonType.AutoContinuous => "Auto: one document\n",
                ButtonType.AutoIndividual => "Auto: one file per sheet\n",
                _ => "",
            };
            return $"{type}{Messages.TypeName(Button.FileType)}, {Button.Scan.Dpi} dpi";
        }
    }

    public void ShowScanProgress(int pages)
    {
        PageCount = pages;
        StatusText = pages == 0 ? "Scanning…" : $"Scanning, {Messages.Pages(pages)}";
    }

    /// <summary>Shows the state of auto scan if this card's button is the active one.</summary>
    public void ShowAuto(AutoScanController auto)
    {
        IsOn = auto.Active?.Id == Button.Id;
        IsPaused = IsOn && auto.State == AutoState.Paused;
        PageCount = IsOn ? auto.PageCount : 0;
        CanFinish = IsOn && Button.Type != ButtonType.AutoIndividual && PageCount > 0;
        CanGoNext = IsOn && IsGroup && auto.State is (AutoState.WaitingForPaper or AutoState.FinishCountdown)
            && (PageCount == 0 || auto.Step < auto.StepCount - 1); // after the last document there is only Finish
        NextText = PageCount > 0 ? "Next document" : "Skip";
        if (!IsOn)
        {
            if (IsAuto) StatusText = auto.StoppedEarly is { } stopped && stopped.Group.Id == Button.Id
                ? $"Stopped, no paper. Not scanned: {string.Join(", ", stopped.Missing.Select(b => b.Name))}." : "";
            return;
        }
        if (IsGroup)
        {
            var document = $"{auto.Current!.Name} ({auto.Step + 1} of {auto.StepCount})";
            StatusText = auto.State switch
            {
                AutoState.Scanning => $"{document}: scanning, {Messages.Pages(PageCount)}",
                AutoState.FinishCountdown => $"{document}: {Messages.Pages(PageCount)}. {(auto.Step < auto.StepCount - 1 ? "Next document" : "Finishes")} in {auto.SecondsLeft} s",
                AutoState.Saving => $"{document}: saving…",
                AutoState.Paused when auto.Problem is { } trouble => $"{document}: {Messages.For(trouble)}",
                AutoState.Paused => $"{document} is not saved yet.",
                _ => $"Feed {document}. Stops in {auto.SecondsLeft} s",
            };
            return;
        }
        var individual = Button.Type == ButtonType.AutoIndividual;
        var saved = individual && PageCount > 0 ? $" {PageCount} saved." : "";
        StatusText = auto.State switch
        {
            AutoState.Scanning => individual ? $"Scanning…{saved}" : $"Scanning, {Messages.Pages(PageCount)}",
            AutoState.FinishCountdown => $"{Messages.Pages(PageCount)}. Saves in {auto.SecondsLeft} s",
            AutoState.Saving => "Saving…",
            AutoState.Paused when auto.Problem is { } problem => Messages.For(problem),
            AutoState.Paused => "The scan is not saved yet.",
            _ => $"Waiting for paper.{saved}",
        };
    }
}
