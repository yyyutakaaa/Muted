using System.IO;
using System.Reflection;
using System.Windows.Threading;
using Muted.App.Services;
using Muted.App.ViewModels;
using Muted.Audio.Windows.Devices;
using Muted.Audio.Windows.Engine;
using Muted.Core.Audio;
using Muted.Core.Settings;

namespace Muted.Audio.Windows.Tests;

/// <summary>
/// The view model without a window and without devices. No microphone is ever opened: the
/// device lists stay empty, so every start stops at "select a device".
/// </summary>
public sealed class MainViewModelTests
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    [Fact]
    public void ProfileSwitch_KeepsTheMicrophoneMuted() => Run(async model =>
    {
        PretendRunning(model);
        model.IsMuted = true;

        var other = OtherProfile(model);
        await model.ApplyProfileAsync(other);

        Assert.Equal(other, model.ActiveProfileId);
        Assert.True(model.IsMuted);
    });

    [Fact]
    public void ProfileSwitch_KeepsTheMicrophoneOpenWithStartMuted() => Run(async model =>
    {
        model.StartMuted = true;
        PretendRunning(model);
        model.IsMuted = false;

        await model.ApplyProfileAsync(OtherProfile(model));

        Assert.False(model.IsMuted);
    });

    [Fact]
    public void Home_SaysWhenNoiseRemovalIsOff() => Run(model =>
    {
        PretendRunning(model);
        Assert.Equal("Live", model.HomeHeadline);

        model.SuppressionEnabled = false;

        Assert.Equal("Filter off", model.HomeHeadline);
        return Task.CompletedTask;
    });

    [Fact]
    public void StudioVoice_SwitchesNoiseRemovalBackOn() => Run(model =>
    {
        model.SuppressionEnabled = false;

        model.StudioVoice = true;

        Assert.True(model.SuppressionEnabled);
        return Task.CompletedTask;
    });

    [Fact]
    public void ProfileSwitch_KeepsTheSoundGoing() => Run(async model =>
    {
        PretendRunning(model);
        model.Mode = SoundMode.Game;
        model.OutputGain = 2;
        model.NewProfileName = "Gaming";
        model.SaveProfileCommand.Execute(null);
        var gaming = model.ActiveProfileId!;
        model.Mode = SoundMode.Everyday;
        model.OutputGain = 1;

        await model.ApplyProfileAsync(gaming);

        // There are no devices here, so a restart would have ended in an error.
        Assert.True(model.IsRunning);
        Assert.False(model.HasError);
        Assert.Equal(SoundMode.Game, model.Mode);
        Assert.Equal(2, model.OutputGain);
    });

    [Fact]
    public void ChoosingAMode_SwitchesNoiseRemovalBackOn() => Run(model =>
    {
        model.SuppressionEnabled = false;

        model.Mode = SoundMode.Game;

        Assert.True(model.SuppressionEnabled);
        return Task.CompletedTask;
    });

    [Fact]
    public void Back_ReturnsToThePageYouCameFrom() => Run(model =>
    {
        model.OpenPage(AppPage.Sound);
        model.OpenPage(AppPage.VoiceTest);
        model.GoBackCommand.Execute(null);
        Assert.Equal(AppPage.Sound, model.SelectedPage);
        model.GoBackCommand.Execute(null);
        Assert.Equal(AppPage.Home, model.SelectedPage);

        // Opened by something else, such as the tray: then the page above it.
        model.SelectedPage = AppPage.Devices;
        model.GoBackCommand.Execute(null);
        Assert.Equal(AppPage.Settings, model.SelectedPage);
        return Task.CompletedTask;
    });

    [Fact]
    public void StartingOver_AlsoDeletesTheRecordingOfYourVoice() => Run(async model =>
    {
        var store = (JsonSettingsStore)typeof(MainViewModel).GetField("_settingsStore", Flags)!.GetValue(model)!;
        var sample = store.PathOf("voice-sample.wav");
        Directory.CreateDirectory(Path.GetDirectoryName(sample)!);
        await File.WriteAllBytesAsync(sample, new byte[64]);
        model.Mode = SoundMode.Game;

        await (Task)typeof(MainViewModel).GetMethod("StartOverAsync", Flags)!.Invoke(model, null)!;

        Assert.False(File.Exists(sample));
        Assert.Equal(new AppSettings().Mode, model.Mode);
    });

    [Fact]
    public void AStoppedMuted_ShowsNoNumbers() => Run(model =>
    {
        PretendRunning(model);
        typeof(MainViewModel).GetProperty(nameof(MainViewModel.EngineState), Flags)!.SetValue(model, AudioEngineState.Stopped);

        Assert.Equal(string.Empty, model.NoiseRemovedText);
        Assert.Equal(string.Empty, model.LoudnessWord);
        return Task.CompletedTask;
    });

    /// <summary>Saves what is set now as a second profile, and returns the one that is not in use.</summary>
    private static string OtherProfile(MainViewModel model)
    {
        model.NewProfileName = "Second";
        model.SaveProfileCommand.Execute(null);
        return model.Profiles.Single(profile => profile.Id != model.ActiveProfileId).Id;
    }

    [Fact]
    public void Tour_ComesOnceAfterAnUpdate() => Run(model =>
    {
        Initialize(model, new AppSettings { SetupCompleted = true });
        Assert.True(model.Tour.IsOpen);
        Assert.True(model.Tour.IsWelcome);

        model.Tour.SkipCommand.Execute(null);

        Assert.False(model.Tour.IsOpen);
        var saved = Saved(model);
        Assert.Equal(TourViewModel.Edition, saved.TourSeen);

        Initialize(model, saved);
        Assert.False(model.Tour.IsOpen);
        return Task.CompletedTask;
    });

    [Fact]
    public void Tour_WaitsUntilSetupIsDone() => Run(model =>
    {
        Initialize(model, new AppSettings());
        Assert.False(model.Tour.IsOpen);

        model.FinishSetupCommand.Execute(null);

        Assert.True(model.Tour.IsOpen);
        return Task.CompletedTask;
    });

    [Fact]
    public void MinimalMode_LeavesOutTheExtrasAndKeepsTheirSettings() => Run(async model =>
    {
        var before = new AppSettings
        {
            MinimalMode = true,
            Mode = SoundMode.Meeting,
            StudioVoice = true,
            EchoCancellationEnabled = true,
            MonitorEnabled = true,
            OverlayEnabled = true,
            OverlaySize = 0.7f,
            ListeningEnabled = true,
            OnlyMyVoice = true,
            ShoutGuardEnabled = true,
            AutoProfileEnabled = true,
            TourSeen = TourViewModel.Edition
        }.Normalize();
        Initialize(model, before);

        Assert.True(model.IsMinimal);
        Assert.False(model.CanUseMeeting);
        Assert.Equal(SoundMode.Game, model.Mode);
        var options = Build<SuppressionOptions>(model, "BuildSuppressionOptions");
        Assert.False(options.StudioVoice || options.Meeting || options.OnlyMyVoice);
        Assert.False(Build<EchoOptions>(model, "BuildEchoOptions").Enabled);
        Assert.False(Build<MonitorOptions>(model, "BuildMonitorOptions").Enabled);
        Assert.False(((DispatcherTimer)typeof(MainViewModel).GetField("_autoProfileTimer", Flags)!.GetValue(model)!).IsEnabled);

        string? notice = null;
        model.NotificationRequested += (_, message) => notice = message;
        await model.HandleRemoteAsync(new(Muted.Core.Support.RemoteCommand.ToggleOverlay));
        Assert.Contains("Minimal mode", notice);

        // What you choose in Minimal mode is for Minimal mode only.
        model.Mode = SoundMode.Everyday;
        var saved = Saved(model);
        Assert.Equal(SoundMode.Everyday, saved.MinimalSoundMode);
        Assert.Equal(SoundMode.Meeting, saved.Mode);
        Assert.True(saved.EchoCancellationEnabled && saved.MonitorEnabled && saved.OverlayEnabled);
        Assert.Equal(0.7f, saved.OverlaySize);
        Assert.True(saved.ListeningEnabled && saved.OnlyMyVoice && saved.ShoutGuardEnabled && saved.AutoProfileEnabled);

        Initialize(model, saved with { MinimalMode = false });
        Assert.Equal(SoundMode.Meeting, model.Mode);
        Assert.True(model.CanUseMeeting);
        Assert.True(Build<EchoOptions>(model, "BuildEchoOptions").Enabled);
    });

    [Fact]
    public void MinimalMode_IsSavedBeforeMutedRestarts() => Run(async model =>
    {
        var store = (JsonSettingsStore)typeof(MainViewModel).GetField("_settingsStore", Flags)!.GetValue(model)!;
        var restarts = 0;
        model.RestartRequested += (_, _) => restarts++;

        await (Task)typeof(MainViewModel).GetMethod("SwitchMinimalModeAsync", Flags)!.Invoke(model, [true])!;

        Assert.Equal(1, restarts);
        Assert.True((await store.LoadAsync()).MinimalMode);

        // This copy stays what it was until it is gone.
        Assert.False(model.IsMinimal);
        Assert.True(model.MinimalMode);
    });

    private static T Build<T>(MainViewModel model, string method) =>
        (T)typeof(MainViewModel).GetMethod(method, Flags)!.Invoke(model, null)!;

    /// <summary>What a start does once the settings are read, without looking for devices.</summary>
    private static void Initialize(MainViewModel model, AppSettings settings)
    {
        typeof(MainViewModel).GetMethod("LoadSettings", Flags)!.Invoke(model, [settings]);
        typeof(MainViewModel).GetMethod("StartGrowth", Flags)!.Invoke(model, null);
    }

    private static AppSettings Saved(MainViewModel model) =>
        (AppSettings)typeof(MainViewModel).GetMethod("BuildSettings", Flags)!.Invoke(model, null)!;

    private static void PretendRunning(MainViewModel model) =>
        typeof(MainViewModel).GetProperty(nameof(MainViewModel.EngineState), Flags)!
            .SetValue(model, AudioEngineState.Running);

    /// <summary>Runs a test on its own UI thread with a pumping dispatcher.</summary>
    private static void Run(Func<MainViewModel, Task> test)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            var folder = Path.Combine(Path.GetTempPath(), "Muted-model-" + Guid.NewGuid());
            _ = dispatcher.BeginInvoke(async () =>
            {
                try
                {
                    var log = new FileLog();
                    using var catalog = new WasapiDeviceCatalog();
                    var model = new MainViewModel(
                        new RealtimeAudioEngine(),
                        catalog,
                        new JsonSettingsStore(folder),
                        new StartupService(),
                        new UpdateCoordinator(new UpdateService(log)),
                        log);
                    try
                    {
                        typeof(MainViewModel).GetMethod("LoadSettings", Flags)!.Invoke(model, [new AppSettings()]);
                        await test(model);
                    }
                    finally
                    {
                        await model.DisposeAsync();
                    }
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
                finally
                {
                    dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                }
            });
            Dispatcher.Run();
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "The view model test did not finish.");
        if (failure is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
