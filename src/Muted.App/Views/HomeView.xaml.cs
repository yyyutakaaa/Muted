using System.Windows;
using Muted.App.ViewModels;

namespace Muted.App.Views;

/// <summary>What Muted does right now, and the few things you change every day.</summary>
public partial class HomeView : System.Windows.Controls.UserControl
{
    public HomeView() => InitializeComponent();

    /// <summary>Opens the voice test and starts recording, because that is what the button says.</summary>
    private void Test_OnClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel model)
        {
            return;
        }

        model.OpenPageCommand.Execute(AppPage.VoiceTest);
        if (model.StartRecordingCommand.CanExecute(null))
        {
            model.StartRecordingCommand.Execute(null);
        }
    }
}
