using QuickScan.App.ViewModels;
using Wpf.Ui.Controls;

namespace QuickScan.Tests;

public class AppearanceTests
{
    [Fact]
    public void EveryIconExists() =>
        Assert.All(Appearance.Icons.Values, name => Assert.True(Enum.TryParse<SymbolRegular>(name, out _), name));
}
