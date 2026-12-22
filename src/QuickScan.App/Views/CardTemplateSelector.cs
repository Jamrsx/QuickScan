using System.Windows;
using System.Windows.Controls;

namespace QuickScan.App.Views;

/// <summary>Stands for the "New button" card at the end of the list.</summary>
public sealed class NewCard;

public sealed class CardTemplateSelector : DataTemplateSelector
{
    public DataTemplate? NewCard { get; set; }
    public DataTemplate? ButtonCard { get; set; }

    public override DataTemplate? SelectTemplate(object item, DependencyObject container) => item is NewCard ? NewCard : ButtonCard;
}
