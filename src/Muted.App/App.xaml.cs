using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using Muted.App.Services;
using Muted.App.ViewModels;
using Muted.Audio.Windows.Devices;
using Muted.Audio.Windows.Engine;
using Muted.Core.Audio;
using Muted.Core.Support;

namespace Muted.App;

public partial class App : System.Windows.Application
{
    // Only for a restart by Muted itself. Nobody has to know these, so they are not in the manual.
    private const string RestartedArgument = "--restarted";
    private const string KeepMutedArgument = "--keep-muted";

    private SingleInstanceService? _singleInstance;
    private WasapiDeviceCatalog? _deviceCatalog;
    private TrayService? _tray;
    private GlobalHotkeyService? _hotkeys;
    private ThemeService? _theme;
    private MainViewModel? _viewModel;
    private MainWindow? _window;
    private CompactWindow? _compactWindow;
    private OverlayWindow? _overlayWindow;
    private FileLog? _log;
    private UpdateCoordinator? _updateCoordinator;
    private DispatcherTimer? _updateTimer;
    private string? _announcedUpdate;
    private int _exitRequested;
    private bool _startAgain;
    private bool _showedTrayHint;

    // Three errors in half a minute is no longer a stray one.
    private readonly ErrorBurst _uiErrors = new(limit: 3, window: TimeSpan.FromSeconds(30));
    private bool _uiErrorDialogOpen;

    protected override async void OnStartup(StartupEventArgs eventArgs)
    {
        base.OnStartup(eventArgs);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        _log = new FileLog();

        // "Muted.exe --toggle-mute" from a Stream Deck button or a script: hand it to the
        // copy that is already running, quietly, and leave.
        var request = CommandLine.Parse(eventArgs.Args);
        var onlyCommand = request is { Command: not RemoteCommand.Show };
        _singleInstance = new SingleInstanceService(activateExisting: !onlyCommand);
        if (!_singleInstance.IsPrimary)
        {
            if (onlyCommand && !SingleInstanceService.TrySend(request!.Value))
            {
                _log.Write(new InvalidOperationException("The running copy did not answer."), "Send command");
            }

            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        try
        {
            if (SynchronizationContext.Current is null)
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher));
            }

            var settingsStore = new JsonSettingsStore();
            var settings = await settingsStore.LoadAsync();
            if (settingsStore.LoadNotice is { } loadNotice)
            {
                _log.WriteMessage(loadNotice);
            }

            _theme = new ThemeService(Resources, Dispatcher);
            _theme.Changed += OnThemeChanged;
            _theme.Apply(settings.Theme, settings.UseSystemAccentColor);

            var updateService = new UpdateService(_log);
            _ = Task.Run(updateService.CleanUpOldInstallers);
            _updateCoordinator = new UpdateCoordinator(updateService);
            _updateCoordinator.InstallStarted += (_, _) => Dispatcher.BeginInvoke(RequestExit);
            _deviceCatalog = new WasapiDeviceCatalog();
            var engine = new RealtimeAudioEngine();
            _viewModel = new MainViewModel(
                engine,
                _deviceCatalog,
                settingsStore,
                new StartupService(),
                _updateCoordinator,
                _log);
            _viewModel.RestartRequested += (_, _) => Dispatcher.BeginInvoke(Restart);
            await _viewModel.InitializeAsync(settings, keepMuted: HasArgument(eventArgs, KeepMutedArgument));

            _window = new MainWindow(_viewModel);
            MainWindow = _window;
            _window.Closing += OnWindowClosing;
            _window.StateChanged += OnWindowStateChanged;
            _window.IsVisibleChanged += OnWindowVisibilityChanged;

            _hotkeys = new GlobalHotkeyService(_log);
            _hotkeys.Triggered += OnHotkeyTriggered;
            _viewModel.HotkeysChanged += (_, _) => RefreshHotkeys();
            _viewModel.ShowWindowRequested += (_, _) => Dispatcher.BeginInvoke(ShowMainWindow);
            RefreshHotkeys();

            _tray = new TrayService(_viewModel.IsMinimal);
            _viewModel.NotificationRequested += (_, message) => _tray?.ShowBalloon("Muted", message);
            _tray.OpenRequested += (_, _) => Dispatcher.Invoke(ShowMainWindow);
            _tray.ToggleRequested += (_, _) => Dispatcher.Invoke(() => Execute(_viewModel.ToggleCommand));
            _tray.MuteRequested += (_, _) => Dispatcher.Invoke(() => Execute(_viewModel.ToggleMuteCommand));
            _tray.SuppressionToggleRequested += (_, _) =>
                Dispatcher.Invoke(() => Execute(_viewModel.ToggleSuppressionCommand));
            _tray.MonitorToggleRequested += (_, _) =>
                Dispatcher.Invoke(() => _viewModel.MonitorEnabled = !_viewModel.MonitorEnabled);
            _tray.CompactToggleRequested += (_, _) =>
                Dispatcher.Invoke(() => _viewModel.CompactMode = !_viewModel.CompactMode);
            _tray.ModeRequested += (_, mode) => Dispatcher.Invoke(() => _viewModel.Mode = mode);
            _tray.ProfileRequested += (_, args) => Dispatcher.Invoke(() =>
                _ = _viewModel.ApplyProfileAsync(args.ProfileId));
            _tray.DiagnosticsRequested += (_, _) => Dispatcher.Invoke(() =>
            {
                ShowMainWindow();
                _window.ShowDiagnostics();
            });
            _tray.ExitRequested += (_, _) => Dispatcher.Invoke(RequestExit);
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            UpdateTrayState();
            if ((settingsStore.LoadNotice ?? _viewModel.StartupNotice) is { } startupNotice)
            {
                _tray.ShowBalloon("Muted", startupNotice);
            }

            // Someone who just clicked the switch for Minimal mode wants to see the window again.
            var restarted = HasArgument(eventArgs, RestartedArgument);
            var startMinimized = !restarted && (HasArgument(eventArgs, "--minimized") || settings.StartMinimized);
            if (_viewModel.CompactMode)
            {
                ApplyCompactMode(showWindow: !startMinimized);
            }
            else if (!startMinimized)
            {
                _window.Show();
            }
            else if (!settings.MinimizeToTray)
            {
                _window.Show();
                _window.WindowState = WindowState.Minimized;
            }

            _singleInstance.ActivationRequested += (_, _) => Dispatcher.BeginInvoke(ShowMainWindow);
            _singleInstance.CommandReceived += (_, command) => Dispatcher.BeginInvoke(() => RunCommand(command));
            UpdateOverlay();

            // A command can also start Muted, like a profile button pressed before launch.
            if (onlyCommand)
            {
                RunCommand(request!.Value);
            }

            if (!restarted)
            {
                _ = CheckForUpdateAsync();
            }

            // Muted often runs for days in the tray, so one check at startup is not enough.
            _updateTimer = new DispatcherTimer { Interval = TimeSpan.FromHours(6) };
            _updateTimer.Tick += (_, _) => _ = AnnounceUpdateAsync();
            _updateTimer.Start();
        }
        catch (Exception exception)
        {
            _log.Write(exception, "Start application");
            System.Windows.MessageBox.Show(
                $"Muted could not start.{Environment.NewLine}{Environment.NewLine}{exception.Message}",
                "Muted",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            RequestExit();
        }
    }

    private async void RunCommand(RemoteRequest request)
    {
        try
        {
            if (_viewModel is not null)
            {
                await _viewModel.HandleRemoteAsync(request);
            }
        }
        catch (Exception exception)
        {
            _log?.Write(exception, "Run command " + request.Serialize());
        }
    }

    /// <summary>The in-game pill shows only while audio runs, so it never claims "Live" when it is not.</summary>
    private void UpdateOverlay()
    {
        if (_viewModel is null)
        {
            return;
        }

        var show = _viewModel.OverlayEnabled && _viewModel.IsRunning && !_viewModel.IsMinimal;
        if (show)
        {
            _overlayWindow ??= new OverlayWindow(_viewModel);
            if (!_overlayWindow.IsVisible)
            {
                _overlayWindow.Show();
                _overlayWindow.PlaceOnScreen();
            }
        }
        else
        {
            _overlayWindow?.Hide();
        }
    }

    private static void Execute(System.Windows.Input.ICommand command)
    {
        if (command.CanExecute(null))
        {
            command.Execute(null);
        }
    }

    private async Task CheckForUpdateAsync()
    {
        if (_updateCoordinator is null || _viewModel is null)
        {
            return;
        }

        var result = await _updateCoordinator.CheckAndPromptAsync(
            showNoUpdateMessage: false,
            _window,
            _viewModel.SkippedUpdateVersion,
            _viewModel.UpdateChannel);
        _viewModel.ReportUpdateStatus(result);
    }

    /// <summary>
    /// The check while Muted is running. It only says an update is there: a dialog
    /// in the middle of a call or a game would be in the way.
    /// </summary>
    private async Task AnnounceUpdateAsync()
    {
        if (_updateCoordinator is null || _viewModel is null || Volatile.Read(ref _exitRequested) != 0)
        {
            return;
        }

        try
        {
            var name = await _updateCoordinator.FindUpdateAsync(_viewModel.UpdateChannel);
            if (name is null ||
                string.Equals(name, _viewModel.SkippedUpdateVersion, StringComparison.Ordinal) ||
                string.Equals(name, _announcedUpdate, StringComparison.Ordinal))
            {
                return;
            }

            _announcedUpdate = name;
            _viewModel.ReportUpdateStatus(new UpdatePromptResult($"Muted {name} is available.", false));
            _tray?.ShowBalloon(
                $"Muted {name} is available",
                "Open Muted, then Settings, Updates to install it.");
        }
        catch (Exception exception)
        {
            _log?.Write(exception, "Check for updates in the background");
        }
    }

    private void RefreshHotkeys()
    {
        if (_hotkeys is null || _viewModel is null)
        {
            return;
        }

        _hotkeys.Update(_viewModel.GetHotkeyBindings());
        _viewModel.HotkeysActive = _hotkeys.IsActive;
    }

    private void OnHotkeyTriggered(object? sender, HotkeyEventArgs eventArgs)
    {
        // The hook runs on the UI thread, but a dispatch keeps the callback short.
        Dispatcher.BeginInvoke(() => _viewModel?.HandleHotkey(eventArgs.Action, eventArgs.IsPressed));
    }

    private void OnWindowClosing(object? sender, CancelEventArgs eventArgs)
    {
        if (Volatile.Read(ref _exitRequested) != 0 || _window is null || _viewModel is null)
        {
            return;
        }

        eventArgs.Cancel = true;
        if (_viewModel.MinimizeToTray)
        {
            _window.Hide();
            if (!_showedTrayHint)
            {
                _showedTrayHint = true;
                _tray?.ShowBalloon("Muted is still running", "Open Muted from the system tray icon.");
            }
        }
        else
        {
            RequestExit();
        }
    }

    private void OnWindowStateChanged(object? sender, EventArgs eventArgs)
    {
        if (_window?.WindowState == WindowState.Minimized)
        {
            if (_viewModel?.MinimizeToTray == true)
            {
                _window.Hide();
            }
            else
            {
                _viewModel?.SetUiVisible(false);
            }
        }
        else if (_window?.IsVisible == true)
        {
            _viewModel?.SetUiVisible(true);
        }
    }

    private void OnWindowVisibilityChanged(object sender, DependencyPropertyChangedEventArgs eventArgs) =>
        UpdateUiVisibility();

    private void UpdateUiVisibility() =>
        _viewModel?.SetUiVisible(_window?.IsVisible == true || _compactWindow?.IsVisible == true);

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
    {
        switch (eventArgs.PropertyName)
        {
            case nameof(MainViewModel.OverlayEnabled):
                UpdateOverlay();
                break;
            case nameof(MainViewModel.EngineState):
                UpdateTrayState();
                UpdateOverlay();
                break;
            case nameof(MainViewModel.TraySpeaking):
            case nameof(MainViewModel.IsMuted):
            case nameof(MainViewModel.IsEffectivelyMuted):
            case nameof(MainViewModel.SuppressionEnabled):
            case nameof(MainViewModel.MonitorEnabled):
            case nameof(MainViewModel.Mode):
            case nameof(MainViewModel.SelectedProfile):
            case nameof(MainViewModel.ActiveProfileId):
            case nameof(MainViewModel.Profiles):
                UpdateTrayState();
                break;
            case nameof(MainViewModel.Theme):
            case nameof(MainViewModel.UseSystemAccentColor):
                ApplyTheme();
                break;
            case nameof(MainViewModel.CompactMode):
                UpdateTrayState();
                ApplyCompactMode(showWindow: true);
                break;
        }
    }

    private void ApplyTheme()
    {
        if (_theme is null || _viewModel is null)
        {
            return;
        }

        _theme.Apply(_viewModel.Theme, _viewModel.UseSystemAccentColor);
    }

    /// <summary>
    /// The title bar is drawn by Windows, so it is told about the new palette separately.
    /// This also covers a switch Windows started itself.
    /// </summary>
    private void OnThemeChanged(object? sender, EventArgs eventArgs)
    {
        _window?.ApplyWindowAppearance();
        _compactWindow?.ApplyWindowAppearance();
    }

    /// <summary>Swaps between the full window and the small always-on-top panel.</summary>
    private void ApplyCompactMode(bool showWindow)
    {
        if (_viewModel is null || _window is null)
        {
            return;
        }

        if (_viewModel.CompactMode)
        {
            _window.Hide();
            if (_compactWindow is null)
            {
                _compactWindow = new CompactWindow(_viewModel);
                _compactWindow.HideRequested += (_, _) => _compactWindow?.Hide();
                _compactWindow.IsVisibleChanged += (_, _) => UpdateUiVisibility();
                _compactWindow.Closing += OnCompactWindowClosing;
            }

            if (showWindow)
            {
                _compactWindow.Show();
                _compactWindow.Activate();
            }
        }
        else
        {
            _compactWindow?.Hide();
            if (showWindow)
            {
                ShowMainWindow();
            }
        }

        UpdateUiVisibility();
    }

    private void OnCompactWindowClosing(object? sender, CancelEventArgs eventArgs)
    {
        if (Volatile.Read(ref _exitRequested) != 0)
        {
            return;
        }

        eventArgs.Cancel = true;
        _compactWindow?.Hide();
    }

    private void UpdateTrayState()
    {
        if (_tray is null || _viewModel is null)
        {
            return;
        }

        _tray.UpdateState(new TrayState(
            _viewModel.EngineState,
            _viewModel.IsEffectivelyMuted,
            _viewModel.SuppressionEnabled,
            _viewModel.MonitorEnabled,
            _viewModel.CompactMode,
            _viewModel.Mode,
            _viewModel.ActiveProfileName,
            _viewModel.ActiveProfileId,
            _viewModel.Profiles.ToArray(),
            _viewModel.TraySpeaking));
    }

    private void ShowMainWindow()
    {
        if (_viewModel?.CompactMode == true && _compactWindow is not null)
        {
            _compactWindow.Show();
            _compactWindow.Activate();
            return;
        }

        if (_window is null)
        {
            return;
        }

        _window.Show();
        if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = WindowState.Normal;
        }

        _window.Activate();
        _window.Topmost = true;
        _window.Topmost = false;
        _window.Focus();
    }

    /// <summary>Quit from inside the window, the same way as Quit in the tray menu.</summary>
    internal void Quit() => RequestExit();

    /// <summary>Closes Muted like Quit does, and starts it again once everything is released.</summary>
    private void Restart()
    {
        _startAgain = true;
        RequestExit();
    }

    private void StartAgain(bool keepMuted)
    {
        try
        {
            var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false };
            start.ArgumentList.Add(RestartedArgument);
            if (keepMuted)
            {
                start.ArgumentList.Add(KeepMutedArgument);
            }

            using var process = Process.Start(start);
        }
        catch (Exception exception)
        {
            _log?.Write(exception, "Start again");
            System.Windows.MessageBox.Show(
                "Muted closed, but could not start again. Open it from the Start menu.",
                "Muted",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private static bool HasArgument(StartupEventArgs start, string name) =>
        start.Args.Contains(name, StringComparer.OrdinalIgnoreCase);

    private async void RequestExit()
    {
        if (Interlocked.Exchange(ref _exitRequested, 1) != 0)
        {
            return;
        }

        var keepMuted = _viewModel?.IsMuted == true;
        try
        {
            if (_viewModel is not null)
            {
                _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
                await _viewModel.DisposeAsync();
            }
        }
        catch (Exception exception)
        {
            _log?.Write(exception, "Exit application");
        }
        finally
        {
            if (_hotkeys is not null)
            {
                _hotkeys.Triggered -= OnHotkeyTriggered;
                _hotkeys.Dispose();
                _hotkeys = null;
            }

            if (_theme is not null)
            {
                _theme.Changed -= OnThemeChanged;
                _theme.Dispose();
                _theme = null;
            }

            _compactWindow?.Close();
            _compactWindow = null;
            _overlayWindow?.Close();
            _overlayWindow = null;
            _tray?.Dispose();
            _tray = null;
            _deviceCatalog?.Dispose();
            _deviceCatalog = null;
            _singleInstance?.Dispose();
            _singleInstance = null;
            if (_startAgain)
            {
                StartAgain(keepMuted);
            }

            Shutdown();
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs eventArgs)
    {
        _log?.Write(eventArgs.Exception, "Unhandled UI error");
        eventArgs.Handled = true;

        // The audio runs on its own threads. One error in the window is no reason to
        // cut the microphone in the middle of a call; a run of them is.
        var tooMany = _uiErrors.Register(Environment.TickCount64);
        if (_uiErrorDialogOpen || Volatile.Read(ref _exitRequested) != 0)
        {
            // A message box is already up; this one is in the log and has been counted.
            return;
        }

        var logPath = System.IO.Path.Combine(AppPaths.DataDirectory, "Muted.log");
        _uiErrorDialogOpen = true;
        try
        {
            if (!tooMany)
            {
                System.Windows.MessageBox.Show(
                    "Something went wrong in Muted's window. Your microphone keeps running." +
                    $"{Environment.NewLine}{Environment.NewLine}The details are in {logPath}",
                    "Muted",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }

            // Errors that arrived while that message was open count as well.
            if (!_uiErrors.IsOver)
            {
                return;
            }

            System.Windows.MessageBox.Show(
                "Muted keeps running into errors and will close." +
                $"{Environment.NewLine}{Environment.NewLine}The details are in {logPath}",
                "Muted",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            _uiErrorDialogOpen = false;
        }

        RequestExit();
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs eventArgs)
    {
        _log?.Write(eventArgs.Exception, "Unhandled background error");
        eventArgs.SetObserved();
    }
}
