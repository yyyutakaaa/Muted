using System.Windows;
using Muted.App.Services;

namespace Muted.App.Views;

/// <summary>The version, and who made what.</summary>
public partial class AboutView : System.Windows.Controls.UserControl
{
    private const string SupportUrl = "https://www.buymeacoffee.com/yyyutakaaa";

    public AboutView()
    {
        InitializeComponent();
        VersionText.Text = $"Version {Infrastructure.AppVersion.Display}, {Infrastructure.AppVersion.ChannelAndBuild}";
    }

    private void SupportButton_OnClick(object sender, RoutedEventArgs eventArgs) => Shell.Open(SupportUrl);
}
