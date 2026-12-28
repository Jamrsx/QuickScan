using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using QuickScan.App.ViewModels;

namespace QuickScan.App.Views;

public partial class ButtonEditor : UserControl
{
    public ButtonEditor()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => { if (IsVisible) Dispatcher.BeginInvoke(NameBox.Focus); };
    }

    void OnShowIconsClick(object sender, RoutedEventArgs e)
    {
        if (((MainViewModel)DataContext).Editor is not { } editor) return;
        editor.ShowAllIcons = !editor.ShowAllIcons;
        // The shorter list ends far above the place the user scrolled to.
        if (!editor.ShowAllIcons) Dispatcher.BeginInvoke(IconList.BringIntoView, DispatcherPriority.Loaded);
    }

    void OnAddStepClick(object sender, RoutedEventArgs e)
    {
        if (((MainViewModel)DataContext).Editor is not { } editor) return;
        var menu = new ContextMenu { PlacementTarget = (UIElement)sender, Placement = PlacementMode.Bottom };
        // A text block, so that a name with an underscore is shown as it is.
        foreach (var button in editor.AddableButtons)
            menu.Items.Add(new MenuItem { Header = new TextBlock { Text = button.Name }, Command = editor.AddStepCommand, CommandParameter = button });
        if (menu.Items.Count == 0) menu.Items.Add(new MenuItem { Header = "Make the buttons for your documents first", IsEnabled = false });
        menu.IsOpen = true;
    }

    void OnBrowseClick(object sender, RoutedEventArgs e) => ((MainViewModel)DataContext).PickEditorFolderCommand.Execute(null);
}
