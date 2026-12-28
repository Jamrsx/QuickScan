using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using QuickScan.App.ViewModels;

namespace QuickScan.App.Views;

public partial class ScanCard : UserControl
{
    public ScanCard() => InitializeComponent();

    ButtonCardViewModel Item => (ButtonCardViewModel)DataContext;
    MainViewModel Main => (MainViewModel)Window.GetWindow(this).DataContext;

    void OnMainAreaClick(object sender, RoutedEventArgs e)
    {
        if (!Item.IsAuto) Main.ScanCommand.Execute(Item);
        else if (!Item.IsOn) Main.ToggleAutoCommand.Execute(Item);
    }

    // Checked and Unchecked also fire for screen readers, unlike Click.
    async void OnToggled(object sender, RoutedEventArgs e)
    {
        var toggle = (ToggleButton)sender;
        if (toggle.IsChecked == Item.IsOn) return;
        toggle.IsEnabled = false;
        await Main.ToggleAutoCommand.ExecuteAsync(Item);
        toggle.IsEnabled = true;
        // Show the real state if the request was refused.
        toggle.SetCurrentValue(ToggleButton.IsCheckedProperty, Item.IsOn);
    }

    void OnMenuClick(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = MenuButton, Placement = PlacementMode.Bottom };
        void Add(string text, System.Windows.Input.ICommand command) =>
            menu.Items.Add(new MenuItem { Header = text, Command = command, CommandParameter = Item });
        if (!Item.IsAuto) Add("Scan with a different name", Main.ScanWithNameCommand);
        if (!Item.IsGroup) Add("Open folder", Main.OpenFolderCommand);
        Add("Duplicate", Main.DuplicateCommand);
        menu.Items.Add(new Separator());
        Add("Delete", Main.DeleteCommand);
        menu.IsOpen = true;
    }
}
