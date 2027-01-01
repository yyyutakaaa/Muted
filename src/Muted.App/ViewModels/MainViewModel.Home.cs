using System.ComponentModel;
using Muted.Core.Support;

namespace Muted.App.ViewModels;

/// <summary>What the home screen says, and which page is open.</summary>
internal sealed partial class MainViewModel
{
    /// <summary>True on the home screen; every other page has a title and a way back.</summary>
    public bool IsHomePage => SelectedPage == AppPage.Home;

    public string PageTitle => SelectedPage.Title();

    public string ProcessingActionText => CanStop ? "Stop" : "Start";

    /// <summary>There is something to stop: Muted runs, or it waits for a device to come back.</summary>
    public bool CanStop => IsRunning || IsRecovering;

    public string VoiceTestStateText => IsRecording ? "Recording, " + _recordingTime
        : IsClipPlaying ? "Playing"
        : HasClip ? "Recorded"
        : IsRunning ? "Ready to record" : "Start Muted to record";

    private HomeState HomeState => new(
        IsRunning: IsRunning,
        IsRecovering: IsRecovering,
        IsBusy: IsBusy,
        HasError: HasError,
        IsReady: HasDevices && IsRoutingReady,
        IsMuted: IsEffectivelyMuted,
        WaitsForPushToTalk: IsPushToTalkArmed && !_pushToTalkHeld && !IsMuted && !_previewMuted,
        RemovesNoise: SuppressionEnabled,
        BusyText: StatusText,
        Listeners: Listeners);

    /// <summary>The big line on the home screen: what Muted is doing right now.</summary>
    public string HomeHeadline => HomeStatus.Headline(HomeState);

    /// <summary>The same in a full sentence, for the page that helps you set up your call app.</summary>
    public string HomeDetail => HomeStatus.Detail(HomeState) is { Length: > 0 } detail ? detail
        : !NeedsDeviceSetup ? ""
        : NeedsVirtualCableSetup ? "Install a virtual cable, such as the free VB-CABLE"
        : "Choose the virtual cable under Settings, Devices";

    /// <summary>Everything runs, but nobody hears it: the way to the page that says why.</summary>
    public bool OffersListeningHelp => HomeStatus.OffersListeningHelp(HomeState);

    /// <summary>Noise removal is off while Muted runs, so the home screen offers to turn it on.</summary>
    public bool OffersNoiseRemoval => IsRunning && !SuppressionEnabled;

    /// <summary>Not running and not ready to: the home screen offers to set it up.</summary>
    public bool NeedsDeviceSetup => !IsRunning && !IsBusy && !HasError && !IsRecovering && (!HasDevices || !IsRoutingReady);

    /// <summary>Why the microphone picker is greyed out, as its tooltip; none while it can be changed.</summary>
    public string? MicrophoneLockedText => CanSelectInput ? null
        : FollowDefaultInput ? "Follows the Windows default microphone."
        : "Stop Muted to change the microphone.";

    /// <summary>The strength of the standard noise removal; the AI models have no such knob.</summary>
    public bool CanAdjustNoiseBlend => SuppressionEnabled && !StudioVoice;

    private void RaiseHomeStatus()
    {
        OnPropertyChanged(nameof(HomeHeadline));
        OnPropertyChanged(nameof(HomeDetail));
        OnPropertyChanged(nameof(NeedsDeviceSetup));
        OnPropertyChanged(nameof(OffersNoiseRemoval));
        OnPropertyChanged(nameof(OffersListeningHelp));
        OnPropertyChanged(nameof(MicrophoneLockedText));
    }

    private void OnHomeSourceChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(SelectedPage):
                OnPropertyChanged(nameof(IsHomePage));
                OnPropertyChanged(nameof(PageTitle));
                break;
            case nameof(IsRunning):
                OnPropertyChanged(nameof(ProcessingActionText));
                OnPropertyChanged(nameof(CanStop));
                OnPropertyChanged(nameof(VoiceTestStateText));
                RaiseHomeStatus();
                break;
            case nameof(IsRecording):
            case nameof(IsClipPlaying):
            case nameof(ClipTimeText):
            case nameof(ClipDuration):
                OnPropertyChanged(nameof(VoiceTestStateText));
                break;
            case nameof(IsBusy):
            case nameof(StatusText):
            case nameof(HasError):
            case nameof(IsRecovering):
                OnPropertyChanged(nameof(ProcessingActionText));
                OnPropertyChanged(nameof(CanStop));
                RaiseHomeStatus();
                break;
            case nameof(HasDevices):
            case nameof(IsRoutingReady):
                RaiseHomeStatus();
                break;
            case nameof(IsEffectivelyMuted):
            case nameof(SelectedOutput):
            case nameof(NeedsVirtualCableSetup):
                RaiseHomeStatus();
                break;
            case nameof(SelectedInput):
                RaiseMeetingChanged();
                break;
            case nameof(FollowDefaultInput):
                OnPropertyChanged(nameof(MicrophoneLockedText));
                break;
            case nameof(SuppressionEnabled):
                OnPropertyChanged(nameof(CanAdjustNoiseBlend));
                RaiseHomeStatus();
                break;
            case nameof(OutputGain):
                OnPropertyChanged(nameof(VoiceLevelDb));
                OnPropertyChanged(nameof(VoiceLevelText));
                break;
        }
    }
}
