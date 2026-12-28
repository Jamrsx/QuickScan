using System.ComponentModel;
using QuickScan.Core;

namespace QuickScan.App.ViewModels;

public partial class MainViewModel
{
    ButtonEditorViewModel? example;

    public TutorialViewModel? Tutorial
    {
        get;
        init
        {
            field = value;
            if (value is not null) value.PropertyChanged += OnTutorialChanged;
        }
    }

    /// <summary>The settings step shows the settings of a new button. They close with the step and are not saved.</summary>
    void OnTutorialChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(TutorialViewModel.IsOpen) or nameof(TutorialViewModel.Target))) return;
        if (Tutorial is { IsOpen: true, Target: TutorialTarget.Settings })
            Editor ??= example = new ButtonEditorViewModel(ScanButton.CreateDefault(ButtonType.Normal), true, Cards.Select(c => c.Button).ToList(), capabilities, time);
        else if (example is not null)
        {
            if (Editor == example) Editor = null;
            example = null;
        }
    }
}
