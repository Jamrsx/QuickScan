using System.Windows.Controls;

namespace QuickScan.App.Views;

/// <summary>Covers the app until the right key is entered.</summary>
public partial class ActivationScreen : UserControl
{
    public ActivationScreen() => InitializeComponent();

    public void FocusKey() => KeyBox.Focus();
}
