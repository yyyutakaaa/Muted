using System.Windows;

namespace Muted.App.Views;

/// <summary>How Muted starts, and what closing the window does.</summary>
public partial class StartupView : System.Windows.Controls.UserControl
{
    public StartupView() => InitializeComponent();

    private void Quit_OnClick(object sender, RoutedEventArgs e) =>
        (System.Windows.Application.Current as global::Muted.App.App)?.Quit();
}
