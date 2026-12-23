using CommunityToolkit.Mvvm.ComponentModel;

namespace QuickScan.App.ViewModels;

/// <summary>A button's color: one of the presets, or any color from the wheel or a typed code.</summary>
public class ColorPickerViewModel : ObservableObject
{
    double hue, saturation, brightness;
    string hexText;

    public ColorPickerViewModel(string key)
    {
        Key = key;
        hexText = Appearance.Hex(key);
        (hue, saturation, brightness) = Appearance.ToWheel(hexText);
    }

    /// <summary>What is stored with the button: a preset's name or a code.</summary>
    public string Key { get; private set; }
    public bool IsCustom => Preset is null;

    /// <summary>Null for a custom color. The list also sets null when nothing is selected, which must not lose the color.</summary>
    public string? Preset
    {
        get => Appearance.Colors.ContainsKey(Key) ? Key : null;
        set { if (value is not null && value != Key) Use(value, Appearance.Hex(value)); }
    }

    public double Hue { get => hue; set => Move(ref hue, value); }
    public double Saturation { get => saturation; set => Move(ref saturation, value); }
    public double Brightness { get => brightness; set => Move(ref brightness, value); }

    public string HexText
    {
        get => hexText;
        set
        {
            if (value == hexText) return;
            if (Appearance.ParseHex(value) is { } hex) Use(hex, value);
            else
            {
                hexText = value;
                Refresh();
            }
        }
    }

    public string? HexError => Appearance.ParseHex(HexText) is null ? "Use 6 letters or numbers, like #2B7CD3." : null;

    void Use(string key, string text)
    {
        (Key, hexText) = (key, text);
        (hue, saturation, brightness) = Appearance.ToWheel(Appearance.Hex(key));
        Refresh();
    }

    // Keeps the wheel's own position: a code can't tell the hue of black, white or gray.
    void Move(ref double field, double value)
    {
        if (field == value) return;
        field = value;
        Key = hexText = Appearance.FromWheel(hue, saturation, brightness);
        Refresh();
    }

    void Refresh() => OnPropertyChanged(string.Empty);
}
