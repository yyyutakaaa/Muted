using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using Muted.App.Controls;
using Muted.App.Infrastructure;
using Muted.App.ViewModels;
using Muted.App.Views;

namespace Muted.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    internal MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        var area = SystemParameters.WorkArea;
        Width = Math.Min(Width, area.Width - 24);
        Height = Math.Min(Height, area.Height - 24);
        viewModel.PropertyChanged += OnViewModelChanged;
        Closed += (_, _) => viewModel.PropertyChanged -= OnViewModelChanged;
        SourceInitialized += (_, _) => ApplyWindowAppearance();
        ShowPage();
    }

    protected override void OnPreviewKeyDown(System.Windows.Input.KeyEventArgs e)
    {
        // Esc goes back a page, except while you record a shortcut or have a list open: then
        // it cancels that.
        if (e.Key == Key.Escape &&
            Keyboard.FocusedElement is not HotkeyBox { IsRecording: true } &&
            Mouse.Captured is null &&
            _viewModel.GoBackCommand.CanExecute(null))
        {
            _viewModel.GoBackCommand.Execute(null);
            e.Handled = true;
        }

        base.OnPreviewKeyDown(e);
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.SelectedPage))
        {
            ShowPage();
        }
    }

    private void ShowPage()
    {
        PageHost.Content = CreatePage(_viewModel.SelectedPage);
        PageScroll.ScrollToTop();
    }

    internal static FrameworkElement CreatePage(AppPage page) => page switch
    {
        AppPage.Sound => new SoundView(),
        AppPage.Tuning => new TuningView(),
        AppPage.VoiceTest => new VoiceTestView(),
        AppPage.Listening => new ListeningView(),
        AppPage.Expert => new ExpertView(),
        AppPage.Settings => new SettingsView(),
        AppPage.Devices => new DevicesView(),
        AppPage.CallApp => new CallAppView(),
        AppPage.Shortcuts => new ShortcutsView(),
        AppPage.Profiles => new ProfilesView(),
        AppPage.Startup => new StartupView(),
        AppPage.Indicators => new IndicatorsView(),
        AppPage.Appearance => new AppearanceView(),
        AppPage.Updates => new UpdatesView(),
        AppPage.Help => new HelpView(),
        AppPage.About => new AboutView(),
        _ => new HomeView()
    };

    internal void ShowDiagnostics()
    {
        _viewModel.SelectedPage = AppPage.Help;
        if (_viewModel.RunDiagnosticsCommand.CanExecute(null))
        {
            _viewModel.RunDiagnosticsCommand.Execute(null);
        }
    }

    internal void ApplyWindowAppearance() => WindowFrame.Tint(this);
}
