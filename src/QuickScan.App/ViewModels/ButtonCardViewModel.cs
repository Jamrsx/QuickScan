using CommunityToolkit.Mvvm.ComponentModel;
using QuickScan.Core;

namespace QuickScan.App.ViewModels;

public partial class ButtonCardViewModel(ScanButton button) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Name), nameof(Details), nameof(IsAuto), nameof(IsNormal), nameof(ColorKey), nameof(IconKey))]
    public partial ScanButton Button { get; set; } = button;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsActive))]
    public partial bool IsScanning { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsActive))]
    public partial bool IsOn { get; set; }

    [ObservableProperty] public partial bool IsPaused { get; set; }
    [ObservableProperty] public partial bool CanFinish { get; set; }
    [ObservableProperty] public partial int PageCount { get; set; }
    [ObservableProperty] public partial string StatusText { get; set; } = "";

    public string Name => Button.Name;
    public bool IsAuto => Button.Type != ButtonType.Normal;
    public bool IsNormal => !IsAuto;
    public bool IsActive => IsScanning || IsOn;
    public string ColorKey => Button.ColorKey;
    public string IconKey => Button.IconKey;

    public string Details
    {
        get
        {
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
        CanFinish = IsOn && Button.Type == ButtonType.AutoContinuous && PageCount > 0;
        if (!IsOn)
        {
            if (IsAuto) StatusText = "";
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
