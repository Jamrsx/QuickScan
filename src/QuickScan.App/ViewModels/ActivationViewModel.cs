using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using QuickScan.Core;

namespace QuickScan.App.ViewModels;

public partial class ActivationViewModel(Activation activation) : ObservableObject
{
    [ObservableProperty] public partial string Key { get; set; } = "";
    [ObservableProperty] public partial string? Error { get; private set; }
    [ObservableProperty] public partial bool IsActivated { get; private set; }

    partial void OnKeyChanged(string value) => Error = null;

    // Checking a key is slow on purpose, so it must not block the window.
    public async Task CheckAsync() => IsActivated = await Task.Run(activation.IsActivated);

    [RelayCommand]
    async Task ActivateAsync()
    {
        var key = Key;
        if (await Task.Run(() => activation.Activate(key))) IsActivated = true;
        else Error = string.IsNullOrWhiteSpace(key) ? "Enter the activation key." : "That key isn't right. Check capital letters, then try again.";
    }
}
