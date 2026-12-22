using System.Windows;
using System.Windows.Controls;
using QuickScan.App.ViewModels;

namespace QuickScan.App.Views;

public partial class ButtonEditor : UserControl
{
    public ButtonEditor()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => { if (IsVisible) Dispatcher.BeginInvoke(NameBox.Focus); };
    }

    void OnBrowseClick(object sender, RoutedEventArgs e) => ((MainViewModel)DataContext).PickEditorFolderCommand.Execute(null);
}
