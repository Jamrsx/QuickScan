using QuickScan.App.ViewModels;
using QuickScan.App.Views;
using QuickScan.Core;
using Wpf.Ui.Controls;

namespace QuickScan.Tests;

public class AppearanceTests
{
    [Fact]
    public void EveryIconExists_AndIsOfferedOnce()
    {
        Assert.Equal([], Appearance.Icons.Values.Where(name => !Enum.TryParse<SymbolRegular>(name, out _)).ToArray());
        // Icons outside this range of the font are drawn as a wrong letter.
        Assert.Equal([], Appearance.Icons.Where(i => (int)Enum.Parse<SymbolRegular>(i.Value) is < 0xE000 or > 0xF8FF).Select(i => i.Key).ToArray());
        Assert.Equal(Appearance.Icons.Count, Appearance.Icons.Values.Distinct().Count());
    }

    [Theory]
    [InlineData("Blue", "#2B7CD3")]
    [InlineData("#12ab9F", "#12AB9F")]
    [InlineData("#12", "#2B7CD3")]
    [InlineData("nonsense", "#2B7CD3")]
    public void Hex_UnderstandsNamesAndCodes(string key, string expected) => Assert.Equal(expected, Appearance.Hex(key));

    [Theory]
    [InlineData("#FFFFFF", true)]
    [InlineData("Yellow", true)]
    [InlineData("Blue", false)]
    [InlineData("#000000", false)]
    public void LightColors_GetADarkIcon(string key, bool dark) => Assert.Equal(dark, Appearance.NeedsDarkIcon(key));

    [Fact]
    public void EveryPreset_SurvivesTheTripThroughTheWheel() => Assert.All(Appearance.Colors.Values, hex =>
    {
        var (h, s, b) = Appearance.ToWheel(hex);
        Assert.Equal(hex, Appearance.FromWheel(h, s, b));
    });

    [Theory]
    [InlineData(0, 1, 1, "#FF0000")]
    [InlineData(360, 1, 1, "#FF0000")]
    [InlineData(120, 1, 1, "#00FF00")]
    [InlineData(240, 1, 0.5, "#000080")]
    [InlineData(77, 0, 1, "#FFFFFF")]
    public void FromWheel_GivesTheColor(double hue, double saturation, double brightness, string expected) =>
        Assert.Equal(expected, Appearance.FromWheel(hue, saturation, brightness));

    [Fact]
    public void Picker_WheelMakesACustomColor_AndAPresetReplacesIt()
    {
        var picker = new ColorPickerViewModel("Blue");
        Assert.Equal(("Blue", false), (picker.Preset, picker.IsCustom));
        (picker.Hue, picker.Saturation, picker.Brightness) = (120, 1, 1);
        Assert.Equal(("#00FF00", null, true, "#00FF00"), (picker.Key, picker.Preset, picker.IsCustom, picker.HexText));
        picker.Preset = null; // what the list does when nothing is selected
        Assert.Equal("#00FF00", picker.Key);
        picker.Preset = "Red";
        Assert.Equal(("Red", Appearance.Colors["Red"]), (picker.Key, picker.HexText));
    }

    [Fact]
    public void Picker_KeepsTheHue_WhenTheColorIsBlackOnTheWay()
    {
        var picker = new ColorPickerViewModel("#00FF00") { Brightness = 0 };
        Assert.Equal("#000000", picker.Key);
        picker.Brightness = 1;
        Assert.Equal("#00FF00", picker.Key);
    }

    [Fact]
    public void Picker_TypedCode_CountsOnlyWhenItIsComplete()
    {
        var picker = new ColorPickerViewModel("Blue") { HexText = "ff00" };
        Assert.Equal("Blue", picker.Key);
        Assert.NotNull(picker.HexError);
        picker.HexText = " ff0000 ";
        Assert.Equal(("#FF0000", null, 0d), (picker.Key, picker.HexError, picker.Hue));
    }

    [Theory]
    [InlineData(160, 80, 0, 1)]
    [InlineData(80, 0, 90, 1)]
    [InlineData(0, 80, 180, 1)]
    [InlineData(80, 115, 270, 0.5)]
    public void Wheel_PicksByAngleAndDistance(double x, double y, double hue, double saturation)
    {
        (double, double) picked = default;
        var thread = new Thread(() =>
        {
            var wheel = new ColorWheel { Width = 160, Height = 160 };
            wheel.Measure(new(160, 160));
            wheel.Arrange(new(0, 0, 160, 160));
            wheel.Pick(new(x, y));
            picked = (Math.Round(wheel.Hue), Math.Round(wheel.Saturation, 2));
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Equal((hue, saturation), picked);
    }

    [Fact]
    public void Editor_KeepsACustomColorAndARareIcon()
    {
        var rare = Appearance.IconKeys[^1];
        var button = ScanButton.CreateDefault(ButtonType.Normal) with { Name = "N", Folder = @"C:\x", ColorKey = "#123456", IconKey = rare };
        var editor = new ButtonEditorViewModel(button, false, [], null, TimeProvider.System);
        Assert.Contains(rare, editor.ShownIcons);
        Assert.True(editor.ShownIcons.Count < Appearance.IconKeys.Count);
        editor.ShowAllIcons = true;
        Assert.Equal(Appearance.IconKeys, editor.ShownIcons);
        editor.SelectedIcon = null; // what the list does while its items are replaced
        Assert.Equal(("#123456", rare), (editor.ToButton().ColorKey, editor.ToButton().IconKey));
    }
}
