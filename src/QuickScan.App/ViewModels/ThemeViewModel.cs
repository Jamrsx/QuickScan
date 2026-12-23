using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace QuickScan.App.ViewModels;

/// <summary>Dark or light mode. Follows Windows until the user picks one here.</summary>
public partial class ThemeViewModel : ObservableObject
{
    const string Dark = "dark", Light = "light";
    readonly string file;
    readonly Func<bool> isShownDark;
    readonly Action<bool> show;

    public ThemeViewModel(string folder, Func<bool> isShownDark, Action<bool> show)
    {
        (file, this.isShownDark, this.show) = (Path.Combine(folder, "theme.txt"), isShownDark, show);
        try { Chosen = File.Exists(file) ? File.ReadAllText(file).Trim() switch { Dark => true, Light => false, _ => null } : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>True for dark, false for light, null to follow Windows.</summary>
    public bool? Chosen { get; private set; }
    public bool IsDark => isShownDark();
    public string SwitchText => IsDark ? "Switch to light mode" : "Switch to dark mode";

    /// <summary>Call when Windows changed the look.</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(IsDark));
        OnPropertyChanged(nameof(SwitchText));
    }

    [RelayCommand]
    void Switch()
    {
        var dark = !IsDark;
        Chosen = dark;
        show(dark);
        Refresh();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, dark ? Dark : Light);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // It still applies until the app closes.
        }
    }
}
