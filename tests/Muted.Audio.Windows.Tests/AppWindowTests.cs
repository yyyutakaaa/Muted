using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using Muted.App;
using Muted.App.Controls;
using Muted.App.Services;
using Muted.App.ViewModels;
using Muted.App.Views;
using Muted.Audio.Windows.Devices;
using Muted.Audio.Windows.Engine;
using Muted.Core.Audio;
using Muted.Core.Dsp;
using Muted.Core.Settings;
using Button = System.Windows.Controls.Button;
using ComboBox = System.Windows.Controls.ComboBox;
using RadioButton = System.Windows.Controls.RadioButton;
using TextBox = System.Windows.Controls.TextBox;

namespace Muted.Audio.Windows.Tests;

/// <summary>
/// The real windows, with every page opened in both themes and at the narrowest width. A
/// process can hold one WPF Application only, so this is one test that goes past everything.
/// The pictures it draws are next to the test program.
/// </summary>
public sealed class AppWindowTests
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    [Fact]
    public void EveryPageAndWindowDrawsWell()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                // Load the app's resources without its startup, which would open a microphone.
                var startup = new List<DispatcherOperation>();
                void Capture(object? sender, DispatcherHookEventArgs e) => startup.Add(e.Operation);
                Dispatcher.CurrentDispatcher.Hooks.OperationPosted += Capture;
                var app = new Muted.App.App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                Dispatcher.CurrentDispatcher.Hooks.OperationPosted -= Capture;
                startup.ForEach(operation => operation.Abort());
                app.InitializeComponent();
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                using var theme = new ThemeService(app.Resources, Dispatcher.CurrentDispatcher);

                VerifyFonts(app);
                VerifyColours(app, theme);
                UpdateDialogTests.Verify(theme);
                VerifyMainWindow(theme);
                VerifyMinimalMode(theme);
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromMinutes(3)), "The windows did not finish.");
        if (failure is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }

    /// <summary>A wrong path to a font does not fail: Windows quietly draws Segoe UI instead.</summary>
    private static void VerifyFonts(Muted.App.App app)
    {
        foreach (var (key, weight, file) in new[]
                 {
                     ("BodyFont", FontWeights.Normal, "inter-regular"),
                     ("BodyFont", FontWeights.Medium, "inter-medium"),
                     ("HeadingFont", FontWeights.SemiBold, "montserrat-semibold")
                 })
        {
            var typeface = new Typeface((FontFamily)app.Resources[key], FontStyles.Normal, weight, FontStretches.Normal);
            Assert.True(typeface.TryGetGlyphTypeface(out var glyphs), $"{key} {weight} is not there.");
            Assert.Contains(file, glyphs.FontUri.ToString(), StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Text reads at 4.5:1 or better on every surface, and lines you must see at 3:1.</summary>
    private static void VerifyColours(Muted.App.App app, ThemeService theme)
    {
        Color Colour(string key) => ((SolidColorBrush)app.Resources[key]).Color;
        foreach (var mode in new[] { AppTheme.Dark, AppTheme.Light })
        {
            theme.Apply(mode, false);
            foreach (var surface in new[] { "PageBrush", "RaisedBrush", "HoverBrush" })
            {
                foreach (var text in new[] { "TextBrush", "SecondBrush", "WarningBrush", "ErrorBrush" })
                {
                    Assert.True(
                        ThemeService.Contrast(Colour(text), Colour(surface)) >= 4.5,
                        $"{text} on {surface}, {mode}");
                }
            }

            foreach (var mark in new[] { "OutlineBrush", "VoiceBrush", "MicrophoneRingBrush", "SentRingBrush" })
            {
                Assert.True(ThemeService.Contrast(Colour(mark), Colour("PageBrush")) >= 3, $"{mark}, {mode}");
            }
        }

        // An accent colour of Windows that would disappear is mixed until it shows.
        var page = Color.FromRgb(0x17, 0x16, 0x1E);
        Assert.True(ThemeService.Contrast(ThemeService.MakeReadable(Color.FromRgb(0, 0, 80), page), page) >= 3);
    }

    private static void VerifyMainWindow(ThemeService theme)
    {
        // WPF only writes about a binding to something that does not exist. Here that fails.
        var problems = new StringWriter();
        using var listener = new TextWriterTraceListener(problems);
        PresentationTraceSources.Refresh();
        PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Error;
        PresentationTraceSources.DataBindingSource.Listeners.Add(listener);

        theme.Apply(AppTheme.Dark, false);
        var log = new FileLog();
        var folder = Path.Combine(Path.GetTempPath(), "Muted-window-" + Guid.NewGuid());
        using var catalog = new WasapiDeviceCatalog();
        var model = new MainViewModel(
            new RealtimeAudioEngine(),
            catalog,
            new JsonSettingsStore(folder),
            new StartupService(),
            new UpdateCoordinator(new UpdateService(log)),
            log);
        typeof(MainViewModel).GetMethod("LoadSettings", Flags)!.Invoke(model, [new AppSettings()]);
        var window = new MainWindow(model) { Width = 576, Height = 680 };
        try
        {
            window.Show();
            Pump();
            Save(window, "home-setup");
            PretendDevices(model);
            Pump();
            Save(window, "home-stopped");
            VerifyHomeWhileRunning(window, model, theme);

            // So its page also shows where it sits and how big it is.
            model.OverlayEnabled = true;
            var problemsFound = new List<string>();
            foreach (var (mode, width) in new[] { (AppTheme.Dark, 576), (AppTheme.Light, 576), (AppTheme.Dark, 400) })
            {
                theme.Apply(mode, false);
                window.Width = width;
                foreach (var page in Enum.GetValues<AppPage>())
                {
                    model.SelectedPage = page;
                    Pump();
                    var name = $"{page}-{mode}-{width}".ToLowerInvariant();
                    SavePage(window, name);
                    problemsFound.AddRange(FindProblems(window).Select(problem => $"{name}: {problem}"));
                }
            }

            Set(model, nameof(MainViewModel.ClipDuration), 8.4);
            model.SelectedPage = AppPage.VoiceTest;
            Pump();
            SavePage(window, "voicetest-recorded");
            problemsFound.AddRange(FindProblems(window));
            VerifyProfileMenu(window, model);
            VerifyExplanations(window, model);
            VerifyBack(window, model);
            VerifyTitleBar(window, model);
            problemsFound.AddRange(VerifyTour(window, model, theme));
            VerifySmallWindows(model);
            Assert.True(problemsFound.Count == 0, string.Join(Environment.NewLine, problemsFound.Distinct()));
            Assert.Equal(string.Empty, problems.ToString());
        }
        finally
        {
            PresentationTraceSources.DataBindingSource.Listeners.Remove(listener);
            window.Close();
            var disposal = model.DisposeAsync().AsTask();
            PumpUntil(() => disposal.IsCompleted);
            Assert.True(disposal.IsCompleted, "The view model did not stop.");
            disposal.GetAwaiter().GetResult();
        }
    }

    /// <summary>Minimal mode: Meeting is grey and says why, nothing moves, and the extras are gone.</summary>
    private static void VerifyMinimalMode(ThemeService theme)
    {
        theme.Apply(AppTheme.Dark, false);
        var log = new FileLog();
        using var catalog = new WasapiDeviceCatalog();
        var model = new MainViewModel(
            new RealtimeAudioEngine(),
            catalog,
            new JsonSettingsStore(Path.Combine(Path.GetTempPath(), "Muted-minimal-" + Guid.NewGuid())),
            new StartupService(),
            new UpdateCoordinator(new UpdateService(log)),
            log);
        typeof(MainViewModel).GetMethod("LoadSettings", Flags)!.Invoke(
            model,
            [new AppSettings { MinimalMode = true, EchoCancellationEnabled = true, MonitorEnabled = true }]);
        var window = new MainWindow(model) { Width = 576, Height = 680 };
        try
        {
            window.Show();
            PretendDevices(model);
            model.SetUiVisible(false);
            Set(model, nameof(MainViewModel.EngineState), AudioEngineState.Running);
            PretendSpeech(model.MicrophoneScope, model.Scope);
            Pump();
            var home = Assert.IsType<HomeView>(Host(window).Content);
            var meeting = (RadioButton)home.FindName("MeetingMode");
            Assert.False(meeting.IsEnabled);
            Assert.True(ToolTipService.GetShowOnDisabled(meeting));
            Assert.Equal("Meeting doesn't work in Minimal mode", meeting.ToolTip);
            Assert.True(((RadioButton)home.FindName("GameMode")).IsChecked);
            Assert.True(((RadioButton)home.FindName("EverydayMode")).IsEnabled);
            Assert.False(((VoiceCircles)home.FindName("Circles")).IsFollowing);
            Save(window, "minimal-home");
            model.IsMuted = true;
            Pump();
            Save(window, "minimal-home-muted");
            model.IsMuted = false;

            var problems = new List<string>();
            foreach (var page in Enum.GetValues<AppPage>().Where(page => !page.IsExtra()))
            {
                model.SelectedPage = page;
                Pump();
                SavePage(window, "minimal-" + page.ToString().ToLowerInvariant());
                problems.AddRange(FindProblems(window).Select(problem => $"minimal {page}: {problem}"));
                Assert.DoesNotContain(
                    Descendants(window).OfType<Button>().Where(button => button.IsVisible),
                    button => button.CommandParameter is AppPage target && target.IsExtra());
            }

            var tour = model.Tour;
            foreach (var topic in TourTopic.For(true).Prepend<TourTopic?>(null))
            {
                Assert.True(topic is null || !topic.Page.IsExtra());
                for (tour.StartCommand.Execute(topic); tour.IsOpen; tour.NextCommand.Execute(null))
                {
                    Pump();
                    foreach (var mark in tour.Step.Marks)
                    {
                        Assert.True(window.FindMark(mark) is { IsVisible: true }, $"{tour.Step.Title}: {mark} is not there");
                    }
                }
            }

            Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
        }
        finally
        {
            window.Close();
            var disposal = model.DisposeAsync().AsTask();
            PumpUntil(() => disposal.IsCompleted);
            Assert.True(disposal.IsCompleted, "The view model did not stop.");
        }
    }

    /// <summary>A build machine has no sound card, so the pages get devices that only have a name.</summary>
    private static void PretendDevices(MainViewModel model)
    {
        var microphone = new AudioDeviceInfo("mic", "Microphone (Yeti Stereo Microphone)", AudioDeviceKind.Input, IsDefault: true);
        var cable = new AudioDeviceInfo("cable", "CABLE Input (VB-Audio Virtual Cable)", AudioDeviceKind.Output);
        var speakers = new AudioDeviceInfo("speakers", "Speakers (Realtek(R) Audio)", AudioDeviceKind.Output, IsDefault: true);
        model.InputDevices.Clear();
        model.OutputDevices.Clear();
        model.InputDevices.Add(microphone);
        model.OutputDevices.Add(cable);
        model.OutputDevices.Add(speakers);
        model.SelectedInput = microphone;
        model.SelectedOutput = cable;
        model.SelectedMonitor = speakers;
        Set(model, nameof(MainViewModel.ErrorMessage), null);
        foreach (var name in new[] { "HasDevices", "HasVirtualCable", "NeedsVirtualCableSetup", "IsRoutingReady" })
        {
            typeof(MainViewModel).GetMethod("OnPropertyChanged", Flags)!.Invoke(model, [name]);
        }
    }

    private static void VerifyHomeWhileRunning(MainWindow window, MainViewModel model, ThemeService theme)
    {
        var home = Assert.IsType<HomeView>(Host(window).Content);
        var mute = (Button)home.FindName("MuteButton");
        var stop = (Button)home.FindName("StopButton");
        Assert.Equal("Start", mute.Content);
        Assert.Same(model.ToggleCommand, mute.Command);
        Assert.False(stop.IsVisible);

        // As if nobody looks: then the view model does not overwrite these with real readings.
        model.SetUiVisible(false);
        Set(model, nameof(MainViewModel.EngineState), AudioEngineState.Running);
        Set(model, nameof(MainViewModel.Listeners), new[] { "Discord" });
        Set(model, nameof(MainViewModel.NoiseRemovedText), "34 dB removed");
        Set(model, nameof(MainViewModel.SentLevelDb), -19.5);
        PretendSpeech(model.MicrophoneScope, model.Scope);
        Pump();
        Assert.Equal("Live", model.HomeHeadline);
        Assert.Equal("Discord is listening", model.HomeDetail);
        Assert.Equal("Mute", mute.Content);
        Assert.True(mute.IsEnabled);
        Assert.True(stop.IsVisible);
        Save(window, "home-dark", 2);
        theme.Apply(AppTheme.Light, false);
        Pump();
        Save(window, "home-light", 2);
        theme.Apply(AppTheme.Dark, false);

        // The button stays under your mouse, whatever the words above it say.
        var place = mute.TranslatePoint(new Point(), window);
        mute.Command.Execute(null);
        Pump();
        Assert.Equal("Unmute", mute.Content);
        Save(window, "home-muted");
        theme.Apply(AppTheme.Light, false);
        Pump();
        Save(window, "home-muted-light");
        theme.Apply(AppTheme.Dark, false);
        Assert.Equal(place, mute.TranslatePoint(new Point(), window));
        Assert.Equal("Muted", model.HomeHeadline);
        mute.Command.Execute(null);

        model.SuppressionEnabled = false;
        Pump();
        Save(window, "home-noise-removal-off");
        Assert.Equal(place, mute.TranslatePoint(new Point(), window));
        model.SuppressionEnabled = true;

        Set(model, nameof(MainViewModel.Listeners), Array.Empty<string>());
        model.Mode = SoundMode.Meeting;
        Pump();
        Save(window, "home-meeting");
        Assert.True(model.OffersListeningHelp);
        model.Mode = SoundMode.Everyday;
        Set(model, nameof(MainViewModel.Listeners), new[] { "Discord" });
    }

    private static void PretendSpeech(WaveformScope microphone, WaveformScope sent)
    {
        var random = new Random(3);
        for (var moment = 0; moment < 512; moment++)
        {
            // Words of a few hundred milliseconds with gaps, over a fan, and a few key presses.
            var word = moment % 190 is > 30 and < 160 ? Math.Pow(Math.Abs(Math.Sin(moment * 0.083) * Math.Sin(moment * 0.029)), 1.6) : 0;
            var voice = (float)(0.4 * word * (0.5 + (0.5 * random.NextDouble())));
            var noise = (float)(0.004 + (0.003 * random.NextDouble())) + (moment % 190 is 6 or 14 or 171 or 180 ? 0.05f : 0);
            microphone.Push(Math.Min(1, voice + noise));
            sent.Push(voice);
        }
    }

    /// <summary>What a person would run into: words cut off, and controls a screen reader cannot name.</summary>
    private static IEnumerable<string> FindProblems(MainWindow window)
    {
        var host = Host(window);
        foreach (var element in Descendants(window).OfType<FrameworkElement>().Where(element => element.IsVisible))
        {
            if (element is TextBlock { TextTrimming: TextTrimming.None, Text.Length: > 0 } text &&
                LayoutInformation.GetLayoutClip(text) is not null)
            {
                yield return $"\"{text.Text}\" is cut off";
            }

            if (element is Control { TemplatedParent: null } and (ButtonBase or ComboBox or TextBox or Slider) &&
                UIElementAutomationPeer.CreatePeerForElement(element).GetName().Length == 0)
            {
                yield return $"a {element.GetType().Name} without a name";
            }

            if (element is SettingRow { Description.Length: 0 } row)
            {
                yield return $"\"{row.Title}\" has no explanation";
            }

            if (element is Control && host.IsAncestorOf(element) &&
                element.TranslatePoint(new Point(element.ActualWidth, 0), host).X > host.ActualWidth + 1)
            {
                yield return $"a {element.GetType().Name} sticks out";
            }
        }
    }

    /// <summary>The pages are quiet: an explanation waits until the pointer is still for a moment.</summary>
    private static void VerifyExplanations(MainWindow window, MainViewModel model)
    {
        model.SelectedPage = AppPage.Sound;
        Pump();
        var tile = (SettingRow)((SoundView)Host(window).Content).FindName("WarmVoice");
        Assert.DoesNotContain(Descendants(tile).OfType<TextBlock>(), text => text.Text == tile.Description);

        void Point() => tile.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0)
        {
            RoutedEvent = System.Windows.Input.Mouse.MouseMoveEvent
        });

        Point();
        Pump();
        Assert.Null(HoverHelp.Shown);
        var until = DateTime.UtcNow + (2 * HoverHelp.Delay);
        PumpUntil(() => HoverHelp.Shown is not null || DateTime.UtcNow > until);
        Assert.Equal(tile.Description, HoverHelp.Shown);

        // It does not stay behind on a page that is gone.
        model.SelectedPage = AppPage.Settings;
        Pump();
        Assert.Null(HoverHelp.Shown);
    }

    private static void VerifyProfileMenu(MainWindow window, MainViewModel model)
    {
        model.SelectedPage = AppPage.Profiles;
        Pump();
        var button = (Button)((ProfilesView)Host(window).Content).FindName("ProfileMenuButton");
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Pump();
        var menu = button.ContextMenu!;
        Assert.True(menu.IsOpen);
        Assert.All(menu.Items.OfType<MenuItem>(), item =>
        {
            Assert.Contains("Inter", item.FontFamily.Source);
            Assert.NotNull(item.Command);
        });
        menu.IsOpen = false;
    }

    /// <summary>Back returns to where you came from, not to a fixed page.</summary>
    private static void VerifyBack(MainWindow window, MainViewModel model)
    {
        model.OpenPageCommand.Execute(AppPage.Home);
        model.OpenPageCommand.Execute(AppPage.VoiceTest);
        Pump();
        Assert.IsType<VoiceTestView>(Host(window).Content);
        model.GoBackCommand.Execute(null);
        Pump();
        Assert.IsType<HomeView>(Host(window).Content);
        Assert.False(model.GoBackCommand.CanExecute(null));
    }

    /// <summary>One size, and the small window where other apps have their maximize button.</summary>
    private static void VerifyTitleBar(MainWindow window, MainViewModel model)
    {
        Assert.Equal(ResizeMode.CanMinimize, window.ResizeMode);
        var names = new[] { "HelpButton", "MinimizeButton", "SmallWindowButton", "CloseButton" };
        var buttons = names.Select(name => (Button)window.FindName(name)).ToArray();
        Assert.All(buttons, button => Assert.True(WindowChrome.GetIsHitTestVisibleInChrome(button)));
        Assert.Equal(buttons, buttons.OrderBy(button => button.TranslatePoint(new Point(), window).X));
        Assert.Same(model.ToggleCompactCommand, buttons[2].Command);

        buttons[0].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Pump();
        var menu = buttons[0].ContextMenu!;
        Assert.True(menu.IsOpen);
        Assert.Equal(
            TourTopic.All.Select(topic => topic.Title).Prepend("Short tour"),
            menu.Items.OfType<MenuItem>().Select(item => item.Header));
        SaveElement(menu, "window-help-menu");
        menu.IsOpen = false;
    }

    /// <summary>Goes past every card: what it points at is there, and the card never stands in front of it.</summary>
    private static List<string> VerifyTour(MainWindow window, MainViewModel model, ThemeService theme)
    {
        var problems = new List<string>();
        window.Width = 576;
        var view = (TourView)window.FindName("Tour");
        var tour = model.Tour;
        Assert.False(view.IsVisible);
        Assert.Equal(Enum.GetValues<AppPage>().Order(), TourTopic.All.Select(topic => topic.Page).Distinct().Order());

        tour.Offer();
        Pump();
        Assert.True(view.IsVisible);
        Save(window, "tour-welcome");
        foreach (var mode in new[] { AppTheme.Dark, AppTheme.Light })
        {
            theme.Apply(mode, false);
            tour.StartCommand.Execute(null);
            Assert.Equal("1 of 7", tour.Progress);
            var topics = new Queue<TourTopic>(TourTopic.All);
            var part = "tour";
            for (var card = 1; tour.IsOpen; card++)
            {
                Pump();
                var name = $"{part}-{card:00}-{mode}".ToLowerInvariant();
                Save(window, name);
                problems.AddRange(FindProblems(window).Select(problem => $"{name}: {problem}"));
                foreach (var mark in tour.Step.Marks)
                {
                    Assert.True(window.FindMark(mark) is { IsVisible: true }, $"{name}: {mark} is not there");
                }

                var bounds = view.CardBounds;
                Assert.True(view.Target is { Width: > 40, Height: > 30 }, $"{name}: nothing is lit");
                Assert.True(new Rect(view.RenderSize).Contains(bounds), $"{name}: the card is outside the window");
                Assert.False(bounds.IntersectsWith(view.Target), $"{name}: the card covers what it is about");
                Assert.True(window.IsActive is false || ((Button)view.FindName("NextButton")).IsFocused, $"{name}: Next has no focus");
                Assert.Equal(tour.CanSkip ? "Next" : "Done", tour.NextText);
                tour.NextCommand.Execute(null);
                if (tour.IsOpen)
                {
                    continue;
                }

                if (part == "tour")
                {
                    Assert.Equal(AppPage.Home, model.SelectedPage);
                }

                // And then everything under the question mark.
                if (topics.TryDequeue(out var topic))
                {
                    part = "explain";
                    tour.StartCommand.Execute(topic);
                }
            }

            model.OpenPage(AppPage.Home);
        }

        theme.Apply(AppTheme.Dark, false);

        // One topic stays on its page, and Back goes to where it was asked for.
        tour.StartCommand.Execute(TourTopic.All.Single(topic => topic.Page == AppPage.Profiles));
        Assert.Equal("Done", tour.NextText);
        tour.NextCommand.Execute(null);
        Pump();
        Assert.False(view.IsVisible);
        Assert.Equal(AppPage.Profiles, model.SelectedPage);
        model.GoBackCommand.Execute(null);
        Assert.Equal(AppPage.Home, model.SelectedPage);

        // A page that something else opens ends the tour instead of leaving the wrong card.
        tour.StartCommand.Execute(null);
        model.SelectedPage = AppPage.Help;
        Assert.False(tour.IsOpen);
        model.OpenPage(AppPage.Home);
        return problems;
    }

    private static void VerifySmallWindows(MainViewModel model)
    {
        var compact = new CompactWindow(model);
        compact.Show();
        Pump();
        Assert.InRange(compact.ActualHeight, 100, 240);
        Save(compact, "compact", 2);
        compact.Close();

        foreach (var muted in new[] { false, true })
        {
            model.IsMuted = muted;
            var overlay = new OverlayWindow(model);
            overlay.Show();
            Pump();
            Save(overlay, muted ? "overlay-muted" : "overlay-live", 2);
            overlay.Close();
        }

        model.IsMuted = false;
        VerifyOverlaySize(model);
        VerifyOverlayRests(model);
    }

    /// <summary>It changes while you drag the slider, stays at its edge and keeps a readable word.</summary>
    private static void VerifyOverlaySize(MainViewModel model)
    {
        model.OverlayPosition = OverlayPosition.BottomRight;
        var overlay = new OverlayWindow(model);
        overlay.Show();
        Pump();
        var (width, right, bottom) = (overlay.ActualWidth, overlay.Left + overlay.ActualWidth, overlay.Top + overlay.ActualHeight);
        foreach (var size in new[] { 0.5, 1.5 })
        {
            model.OverlaySize = size;
            Pump();
            Save(overlay, $"overlay-{size * 100:0}", 2);
            Assert.Equal(size > 1, overlay.ActualWidth > width);
            Assert.Equal(right, overlay.Left + overlay.ActualWidth, 1d);
            Assert.Equal(bottom, overlay.Top + overlay.ActualHeight, 1d);
            Assert.True(((TextBlock)overlay.FindName("Word")).FontSize >= 11);
        }

        overlay.Close();
        model.OverlaySize = 1;
        model.OverlayPosition = OverlayPosition.TopCenter;
    }

    /// <summary>It lies over a game, so it may only draw while something moves.</summary>
    private static void VerifyOverlayRests(MainViewModel model)
    {
        model.MicrophoneScope.Clear();
        model.Scope.Clear();
        var overlay = new OverlayWindow(model);
        overlay.Show();
        var circles = (VoiceCircles)overlay.FindName("Circles");
        PumpUntil(() => circles.IsResting);
        Assert.True(circles.IsResting);

        model.IsMuted = true;
        Assert.False(circles.IsResting);
        PumpUntil(() => circles.IsResting);
        Assert.True(circles.IsResting);

        for (var moment = 0; moment < 8; moment++)
        {
            model.MicrophoneScope.Push(0.3f);
        }

        // With the animations of Windows off, like on a server, it never has to follow the screen.
        PumpUntil(() => !circles.IsResting || !SystemParameters.ClientAreaAnimation);
        Assert.Equal(!SystemParameters.ClientAreaAnimation, circles.IsResting);
        overlay.Close();
        model.IsMuted = false;
    }

    private static ContentControl Host(MainWindow window) => (ContentControl)window.FindName("PageHost");

    private static void Set(MainViewModel model, string property, object? value) =>
        typeof(MainViewModel).GetProperty(property, Flags)!.SetValue(model, value);

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            yield return child;
            foreach (var further in Descendants(child))
            {
                yield return further;
            }
        }
    }

    private static void Pump()
    {
        var until = DateTime.UtcNow.AddMilliseconds(120);
        PumpUntil(() => DateTime.UtcNow >= until);
    }

    /// <summary>Runs the dispatcher until the condition holds, for at most 20 seconds.</summary>
    internal static void PumpUntil(Func<bool> done)
    {
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (!done() && DateTime.UtcNow < deadline)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(25) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                frame.Continue = false;
            };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }
    }

    /// <summary>The whole page, also the part you would have to scroll to.</summary>
    private static void SavePage(MainWindow window, string name)
    {
        ShowNow(window);
        var page = Host(window);
        var size = new Size(page.ActualWidth, page.ActualHeight);
        var picture = new DrawingVisual();
        using (var context = picture.RenderOpen())
        {
            context.DrawRectangle(window.Background, null, new Rect(0, 0, size.Width + 48, size.Height + 48));
            context.DrawRectangle(Whole(page), null, new Rect(new Point(24, 24), size));
        }

        Write(picture, new Size(size.Width + 48, size.Height + 48), "page-" + name, 1);
    }

    private static void SaveElement(FrameworkElement element, string name)
    {
        var picture = new DrawingVisual();
        using (var context = picture.RenderOpen())
        {
            context.DrawRectangle(Whole(element), null, new Rect(element.RenderSize));
        }

        Write(picture, element.RenderSize, name, 1);
    }

    internal static void Save(Window window, string name, double scale = 1)
    {
        ShowNow(window);
        var content = (FrameworkElement)window.Content;
        var picture = new DrawingVisual();
        var size = new Size(
            content.ActualWidth + content.Margin.Left + content.Margin.Right,
            content.ActualHeight + content.Margin.Top + content.Margin.Bottom);
        using (var context = picture.RenderOpen())
        {
            context.DrawRectangle(window.Background, null, new Rect(size));
            context.DrawRectangle(
                Whole(content),
                null,
                new Rect(content.Margin.Left, content.Margin.Top, content.ActualWidth, content.ActualHeight));
        }

        Write(picture, size, "window-" + name, scale);
    }

    /// <summary>The circles move with the sound, so a picture has to wait until they are in place.</summary>
    private static void ShowNow(Window window)
    {
        foreach (var circles in Descendants(window).OfType<VoiceCircles>())
        {
            circles.ShowNow();
        }

        foreach (var tour in Descendants(window).OfType<TourView>())
        {
            tour.ShowNow();
        }

        window.UpdateLayout();
    }

    /// <summary>All of an element where it stands, and not only the part that is drawn on.</summary>
    private static VisualBrush Whole(FrameworkElement element) => new(element)
    {
        ViewboxUnits = BrushMappingMode.Absolute,
        Viewbox = new Rect((Point)VisualTreeHelper.GetOffset(element), element.RenderSize)
    };

    private static void Write(Visual picture, Size size, string name, double scale)
    {
        var bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(size.Width * scale),
            (int)Math.Ceiling(size.Height * scale),
            96 * scale,
            96 * scale,
            PixelFormats.Pbgra32);
        bitmap.Render(picture);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = File.Create(Path.Combine(AppContext.BaseDirectory, name + ".png"));
        encoder.Save(output);
    }
}
