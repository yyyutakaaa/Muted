using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Muted.App.Controls;
using Muted.App.Infrastructure;
using Muted.App.ViewModels;
using Muted.App.Views;

using MenuItem = System.Windows.Controls.MenuItem;
using Point = System.Windows.Point;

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
        FillHelpMenu();
        ShowPage();
        Tour.Attach(this, viewModel.Tour);
    }

    internal double TitleBarHeight => TitleBar.Height;

    internal FrameworkElement? PageContent => PageHost.Content as FrameworkElement;

    /// <summary>Something the tour points at, by its name in the open page or in the title bar.</summary>
    internal FrameworkElement? FindMark(string name) =>
        (PageContent?.FindName(name) ?? FindName(name)) as FrameworkElement;

    /// <summary>
    /// Scrolls the page when this part of the window does not fit in it, with its top first;
    /// false when nothing moved.
    /// </summary>
    internal bool ScrollTo(double top, double bottom)
    {
        var start = PageScroll.TranslatePoint(new Point(), this).Y;
        if (top >= start && bottom <= start + PageScroll.ActualHeight)
        {
            return false;
        }

        var before = PageScroll.VerticalOffset;
        var offset = before + top - start;
        PageScroll.ScrollToVerticalOffset(Math.Clamp(offset, 0, PageScroll.ScrollableHeight));
        PageScroll.UpdateLayout();
        return Math.Abs(PageScroll.VerticalOffset - before) > 0.5;
    }

    protected override void OnPreviewKeyDown(System.Windows.Input.KeyEventArgs e)
    {
        // Esc closes the tour or goes back a page, except while you record a shortcut or have a
        // list open: then it cancels that.
        if (e.Key == Key.Escape &&
            Keyboard.FocusedElement is not HotkeyBox { IsRecording: true } &&
            Mouse.Captured is null)
        {
            var command = _viewModel.Tour.IsOpen ? _viewModel.Tour.SkipCommand : _viewModel.GoBackCommand;
            if (command.CanExecute(null))
            {
                command.Execute(null);
                e.Handled = true;
            }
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

    /// <summary>The tour, and the explanation of every page by name.</summary>
    private void FillHelpMenu()
    {
        var items = HelpButton.ContextMenu!.Items;
        items.Add(new MenuItem { Header = "Short tour", Command = _viewModel.Tour.StartCommand });
        items.Add(new Separator());
        foreach (var topic in TourTopic.For(_viewModel.IsMinimal))
        {
            items.Add(new MenuItem { Header = topic.Title, Command = _viewModel.Tour.StartCommand, CommandParameter = topic });
        }
    }

    private void HelpButton_OnClick(object sender, RoutedEventArgs e)
    {
        var menu = HelpButton.ContextMenu!;
        menu.PlacementTarget = HelpButton;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void MinimizeButton_OnClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void CloseButton_OnClick(object sender, RoutedEventArgs e) => Close();

    internal void ApplyWindowAppearance() => WindowFrame.Tint(this);
}
