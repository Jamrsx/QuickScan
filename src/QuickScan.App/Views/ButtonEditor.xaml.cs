using System.Windows;
using System.Windows.Controls;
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

    void OnBrowseClick(object sender, RoutedEventArgs e) => ((MainViewModel)DataContext).PickEditorFolderCommand.Execute(null);
}
