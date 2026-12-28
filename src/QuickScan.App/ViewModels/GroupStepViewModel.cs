using CommunityToolkit.Mvvm.ComponentModel;
using QuickScan.Core;

namespace QuickScan.App.ViewModels;

/// <summary>One place in a group. The same button can have several.</summary>
public partial class GroupStepViewModel(ScanButton button) : ObservableObject
{
    public ScanButton Button { get; } = button;
    public string Name => Button.Name;
    public string ColorKey => Button.ColorKey;
    public string IconKey => Button.IconKey;
    [ObservableProperty] public partial int Number { get; set; }
}
