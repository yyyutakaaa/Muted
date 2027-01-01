using System.Windows;
using System.Windows.Input;
using Muted.App.ViewModels;

namespace Muted.App.Views;

/// <summary>What Muted does right now, and the few things you change every day.</summary>
public partial class HomeView : System.Windows.Controls.UserControl
{
    private bool _pressedStart;

    public HomeView() => InitializeComponent();

    /// <summary>Start becomes Mute under your mouse, so a double click on Start must not mute you.</summary>
    private void MuteButton_OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount > 1 && _pressedStart)
        {
            e.Handled = true;
            return;
        }

        _pressedStart = DataContext is MainViewModel { CanMute: false };
    }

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
