namespace Muted.App.Views;

/// <summary>The way to every page about the app itself.</summary>
public partial class SettingsView : System.Windows.Controls.UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        AboutRow.Tag = $"Version {Infrastructure.AppVersion.Number}, {Infrastructure.AppVersion.ChannelAndBuild}";
    }
}
