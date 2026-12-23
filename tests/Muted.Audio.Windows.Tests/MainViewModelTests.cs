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

        await model.ApplyProfileAsync(model.Profiles[1].Id);

        Assert.Equal(model.Profiles[1].Id, model.ActiveProfileId);
        Assert.True(model.IsMuted);
    });

    [Fact]
    public void ProfileSwitch_KeepsTheMicrophoneOpenWithStartMuted() => Run(async model =>
    {
        model.StartMuted = true;
        PretendRunning(model);
        model.IsMuted = false;

        await model.ApplyProfileAsync(model.Profiles[1].Id);

        Assert.False(model.IsMuted);
    });

    [Fact]
    public void Home_SaysWhenNoiseRemovalIsOff() => Run(model =>
    {
        PretendRunning(model);
        Assert.Equal("Cleaning your mic", model.HomeHeadline);

        model.SuppressionEnabled = false;

        Assert.Equal("Noise removal is off", model.HomeHeadline);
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

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void MeetingPreset_TurnsEchoCancellationOnForSpeakersOnly(bool headphones, bool expected) => Run(async model =>
    {
        var output = new AudioDeviceInfo("listen", "Realtek(R) Audio", AudioDeviceKind.Output, IsHeadphones: headphones);
        model.OutputDevices.Clear();
        model.OutputDevices.Add(output);
        model.SelectedOutput = null;
        model.SelectedEchoReference = output;

        await (Task)typeof(MainViewModel).GetMethod("UsePresetAsync", Flags)!.Invoke(model, ["Meeting"])!;

        Assert.StartsWith("Meeting preset applied.", model.FeatureStatus);
        Assert.Equal(expected, model.EchoCancellationEnabled);
    });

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
