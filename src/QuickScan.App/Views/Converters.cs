using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using QuickScan.App.ViewModels;
using Wpf.Ui.Controls;

namespace QuickScan.App.Views;

/// <summary>Visible for true, for text that isn't empty, and for any other value that isn't null.</summary>
public sealed class ShowWhenConverter : IValueConverter
{
    public bool Inverted { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var show = value switch { null => false, bool b => b, string s => s.Length > 0, _ => true };
        return show != Inverted ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class ColorKeyConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return new SolidColorBrush((Color)ColorConverter.ConvertFromString(Appearance.Hex(value as string)));
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>The icon's own color on a button of the given color.</summary>
public sealed class IconColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Appearance.NeedsDarkIcon(value as string) ? Brushes.Black : Brushes.White;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class IconKeyConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Enum.TryParse<SymbolRegular>(Appearance.Icons.GetValueOrDefault(value as string ?? "", "Document24"), out var icon) ? icon : SymbolRegular.Document24;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class NotConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is false;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is false;
}
