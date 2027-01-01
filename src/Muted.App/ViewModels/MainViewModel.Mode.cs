using Muted.Core.Audio;
using Muted.Core.Settings;
using Muted.Core.Support;

namespace Muted.App.ViewModels;

/// <summary>Game, Everyday or Meeting: which models clean your microphone.</summary>
internal sealed partial class MainViewModel
{
    private SoundMode _mode = SoundMode.Everyday;
    private bool _studioVoice = true;
    private bool _studioRoomTone = true;
    private string _modeHint = string.Empty;
    private bool _modeHasProblem;

    /// <summary>Changing it keeps the sound going: the new model takes over when it is ready.</summary>
    public SoundMode Mode
    {
        get => _mode;
        set
        {
            if (!SetAudioProperty(ref _mode, value))
            {
                return;
            }

            if (!_isApplyingProfile)
            {
                // Picking how your voice is cleaned only makes sense with the cleaning on.
                SuppressionEnabled = true;
            }

            RaiseMeetingChanged();
            RefreshModeStatus();
        }
    }

    /// <summary>The AI models. Off leaves the small standard noise removal, for a very slow PC.</summary>
    public bool StudioVoice
    {
        get => _studioVoice;
        set
        {
            if (value && !_isApplyingProfile)
            {
                // With noise removal switched off the models would be on and clean nothing.
                SuppressionEnabled = true;
            }

            if (SetAudioProperty(ref _studioVoice, value))
            {
                OnPropertyChanged(nameof(CanAdjustNoiseBlend));
                RefreshModeStatus();
            }
        }
    }

    /// <summary>A faint room sound under the cleaned voice instead of dead silence.</summary>
    public bool StudioRoomTone
    {
        get => _studioRoomTone;
        set => SetAudioProperty(ref _studioRoomTone, value);
    }

    /// <summary>One line under the three modes: what this one is for, or what is wrong.</summary>
    public string ModeHint
    {
        get => _modeHint;
        private set => SetProperty(ref _modeHint, value);
    }

    public bool ModeHasProblem
    {
        get => _modeHasProblem;
        private set => SetProperty(ref _modeHasProblem, value);
    }

    private void LoadModeSettings(AppSettings settings)
    {
        _studioVoice = settings.StudioVoice;
        _studioRoomTone = settings.StudioRoomTone;
    }

    private void RefreshModeStatus()
    {
        var state = new ModeState(
            Mode,
            IsRunning,
            RemovesNoise: SuppressionEnabled,
            AiCleaner: IsMinimal ? Mode != SoundMode.Game : StudioVoice,
            Cleaner: IsRunning ? _engine.StudioVoiceStatus : StudioVoiceStatus.Off,
            SteppedDown: _engine.StudioVoiceSteppedDown,
            Meeting: _engine.MeetingStatus);
        var hasProblem = ModeStatus.IsProblem(state);
        if (hasProblem && !ModeHasProblem)
        {
            _log.WriteMessage($"{Mode} does not work here: {_engine.StudioVoiceError ?? _engine.MeetingError ?? "too slow"}");
        }

        ModeHasProblem = hasProblem;
        ModeHint = ModeStatus.Hint(state);
    }
}
