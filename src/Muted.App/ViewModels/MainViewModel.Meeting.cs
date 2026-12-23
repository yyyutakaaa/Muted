using System.IO;
using Muted.App.Infrastructure;
using Muted.Audio.Windows.Speech;
using Muted.Core.Audio;
using Muted.Core.Settings;
using Muted.Core.Speech;

namespace Muted.App.ViewModels;

/// <summary>What Meeting still needs before it can take someone else's voice out.</summary>
internal enum MeetingStep
{
    None,
    Download,
    Record,

    /// <summary>The sample was made on another microphone, where you sound different.</summary>
    RecordAgain
}

/// <summary>Meeting's extra model, and the recording of your voice that it needs.</summary>
internal sealed partial class MainViewModel
{
    private const string VoiceSampleFile = "voice-sample.wav";

    private VoiceSample? _voiceSample;
    private string? _voiceSampleDeviceId;
    private CalibrationRecorder? _voiceRecorder;
    private bool _isRecordingVoice;
    private double _voiceRecordingProgress;
    private string _voiceRecordingNote = string.Empty;

    public ModelDownload MeetingModels { get; private set; } = null!;

    public ModelDownload TuningModels { get; private set; } = null!;

    public RelayCommand RecordVoiceCommand { get; private set; } = null!;

    public RelayCommand CancelRecordVoiceCommand { get; private set; } = null!;

    public MeetingStep MeetingStep =>
        Mode != SoundMode.Meeting || !StudioVoice ? MeetingStep.None
        : !MeetingModels.IsInstalled ? MeetingStep.Download
        : _voiceSample is null ? MeetingStep.Record
        : SelectedInput is { } microphone && _voiceSampleDeviceId is { } recordedOn && recordedOn != microphone.Id ? MeetingStep.RecordAgain
        : MeetingStep.None;

    public bool MeetingNeedsVoice => MeetingStep is MeetingStep.Record or MeetingStep.RecordAgain;

    public string MeetingStepText => MeetingStep switch
    {
        MeetingStep.Record =>
            "Meeting has to know which voice is yours. Read a few lines aloud while nobody else talks. The recording stays on this PC.",
        MeetingStep.RecordAgain =>
            "You recorded your voice on another microphone, and you sound different on this one. Record it again.",
        _ => string.Empty
    };

    public string VoiceReadingText => VoiceSampleTake.ReadingText;

    public bool IsRecordingVoice
    {
        get => _isRecordingVoice;
        private set
        {
            if (SetProperty(ref _isRecordingVoice, value))
            {
                RefreshVoiceRecordingCommands();
            }
        }
    }

    public double VoiceRecordingProgress
    {
        get => _voiceRecordingProgress;
        private set => SetProperty(ref _voiceRecordingProgress, value);
    }

    /// <summary>Why the last recording was not used, or that Muted has to run first.</summary>
    public string VoiceRecordingNote
    {
        get => _voiceRecordingNote;
        private set => SetProperty(ref _voiceRecordingNote, value);
    }

    private void InitializeMeeting()
    {
        MeetingModels = new ModelDownload(ModelPack.Meeting, _log);
        TuningModels = new ModelDownload(ModelPack.Tuning, _log);

        // The two share a file, so one download can finish the other.
        MeetingModels.Installed += (_, _) => OnModelsInstalled();
        TuningModels.Installed += (_, _) => OnModelsInstalled();
        RecordVoiceCommand = new RelayCommand(RecordVoice, () => IsRunning && !IsRecordingVoice && !IsCalibrating && !IsRecording && !ClipBusy);
        CancelRecordVoiceCommand = new RelayCommand(() => StopRecordingVoice("Stopped. Nothing was kept."), () => IsRecordingVoice);
    }

    private void OnModelsInstalled()
    {
        RaiseMeetingChanged();
        RefreshTuningCommands();
        ApplySuppression();
    }

    private void LoadMeetingSettings(AppSettings settings)
    {
        _voiceSampleDeviceId = settings.VoiceSampleDeviceId;
        _voiceSample = ReadVoiceSample();
    }

    private VoiceSample? ReadVoiceSample()
    {
        try
        {
            var path = _settingsStore.PathOf(VoiceSampleFile);
            if (!File.Exists(path))
            {
                return null;
            }

            using var stream = File.OpenRead(path);
            return VoiceSample.Load(stream);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _log.Write(exception, "Read voice sample");
            return null;
        }
    }

    private void RaiseMeetingChanged()
    {
        OnPropertyChanged(nameof(MeetingStep));
        OnPropertyChanged(nameof(MeetingNeedsVoice));
        OnPropertyChanged(nameof(MeetingStepText));
    }

    private void RefreshVoiceRecordingCommands()
    {
        RecordVoiceCommand?.RaiseCanExecuteChanged();
        CancelRecordVoiceCommand?.RaiseCanExecuteChanged();
    }

    private void RecordVoice()
    {
        try
        {
            var recorder = new CalibrationRecorder(VoiceSampleTake.MaximumSeconds);
            _engine.BeginCalibration(recorder);
            _voiceRecorder = recorder;
            VoiceRecordingNote = string.Empty;
            VoiceRecordingProgress = 0;
            IsRecordingVoice = true;
        }
        catch (InvalidOperationException exception)
        {
            _log.Write(exception, "Record voice sample");
            VoiceRecordingNote = "Another recording is still running.";
        }
    }

    /// <summary>Follows the recording from the feature timer.</summary>
    private void AdvanceVoiceRecording()
    {
        if (!IsRecordingVoice || _voiceRecorder is not { } recorder)
        {
            return;
        }

        var speech = recorder.ProbabilitiesSince(0).Count(VoiceSampleTake.IsSpeech);
        VoiceRecordingProgress = VoiceSampleTake.Progress(speech);
        if (VoiceSampleTake.IsDone(recorder.RecordedFrames, speech))
        {
            _ = FinishRecordingVoiceAsync();
        }
    }

    private void StopRecordingVoice(string note)
    {
        if (!IsRecordingVoice)
        {
            return;
        }

        _engine.EndCalibration();
        _voiceRecorder = null;
        IsRecordingVoice = false;
        VoiceRecordingProgress = 0;
        VoiceRecordingNote = note;
    }

    private async Task FinishRecordingVoiceAsync()
    {
        var recording = _engine.EndCalibration();
        var microphone = SelectedInput?.Id;
        _voiceRecorder = null;
        IsRecordingVoice = false;
        if (recording is null)
        {
            return;
        }

        try
        {
            var (sample, profile) = await Task.Run(() => (VoiceSample.FromRecording(recording.Samples), BuildVoiceProfile(recording, 0)));
            if (sample is null || profile is null)
            {
                VoiceRecordingNote = "There was too little of your voice in it. Try again, a bit louder or closer to the microphone.";
                return;
            }

            await Task.Run(() =>
            {
                using var stream = File.Create(_settingsStore.PathOf(VoiceSampleFile));
                sample.Save(stream);
            });
            _voiceSample = sample;
            _voiceSampleDeviceId = microphone;
            LearnedVoice = profile;
            ApplySuppression();
            QueueSave();
            RaiseMeetingChanged();
            RefreshModeStatus();
        }
        catch (Exception exception)
        {
            _log.Write(exception, "Learn voice for Meeting");
            VoiceRecordingNote = "Your voice could not be saved. Try again.";
        }
    }

    private void ForgetVoiceSample()
    {
        _voiceSample = null;
        _voiceSampleDeviceId = null;
        try
        {
            File.Delete(_settingsStore.PathOf(VoiceSampleFile));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _log.Write(exception, "Delete voice sample");
        }

        ApplySuppression();
        RaiseMeetingChanged();
    }
}
