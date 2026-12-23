using System.Diagnostics;
using System.IO;
using System.Windows.Threading;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using Muted.App.Infrastructure;
using Muted.App.Services;
using Muted.Audio.Windows.Devices;
using Muted.Core.Audio;
using Muted.Core.Dsp;
using Muted.Core.Settings;

namespace Muted.App.ViewModels;

internal sealed partial class MainViewModel
{
    private DispatcherTimer _featureTimer = null!;
    private bool _speakingTrayEnabled = true, _muteReminderEnabled = true, _healthWarningsEnabled = true;
    private bool _pushToTalkSoundsEnabled, _traySpeaking, _previewMuted, _clipBusy, _lastTalkOpen, _isRecording, _isClipPlaying, _suppressTalkCue;
    private const string NothingCounted = "Nothing counted yet.";
    private string _recordingTime = string.Empty;
    private string _featureStatus = string.Empty;
    private string _sessionText = NothingCounted;
    private string _healthWarning = string.Empty;
    private readonly CancellationTokenSource _featureLifetime = new();
    private float[]? _lastClip;
    private AudioClipBuffer? _recordingBuffer;
    private RecordedClipPlayer? _clipPlayer;
    private long _recordingStarted;
    private double _clipPosition, _clipDuration;
    private bool _diagnosisClip;
    private readonly Stopwatch _feedbackClock = Stopwatch.StartNew();
    private readonly AudioFeedbackTracker _feedback = new();
    private bool _cuePlaying;

    public event EventHandler<string>? NotificationRequested;
    public RelayCommand ExportProfilesCommand { get; private set; } = null!;
    public RelayCommand ExportSelectedProfileCommand { get; private set; } = null!;
    public RelayCommand ImportProfilesCommand { get; private set; } = null!;
    public RelayCommand StartRecordingCommand { get; private set; } = null!;
    public RelayCommand StopRecordingCommand { get; private set; } = null!;
    public RelayCommand PlayPauseClipCommand { get; private set; } = null!;
    public RelayCommand ReplayClipCommand { get; private set; } = null!;
    public RelayCommand RewindClipCommand { get; private set; } = null!;
    public RelayCommand SaveClipCommand { get; private set; } = null!;
    public RelayCommand DeleteClipCommand { get; private set; } = null!;
    public bool SpeakingTrayEnabled { get => _speakingTrayEnabled; set { if (SetProperty(ref _speakingTrayEnabled, value)) QueueSave(); } }
    public bool MuteReminderEnabled { get => _muteReminderEnabled; set { if (SetProperty(ref _muteReminderEnabled, value)) QueueSave(); } }
    public bool PushToTalkSoundsEnabled { get => _pushToTalkSoundsEnabled; set { if (SetProperty(ref _pushToTalkSoundsEnabled, value)) QueueSave(); } }
    public bool HealthWarningsEnabled { get => _healthWarningsEnabled; set { if (SetProperty(ref _healthWarningsEnabled, value)) QueueSave(); } }
    public bool TraySpeaking { get => _traySpeaking; private set => SetProperty(ref _traySpeaking, value); }
    public string FeatureStatus { get => _featureStatus; private set => SetProperty(ref _featureStatus, value); }
    public string SessionText { get => _sessionText; private set => SetProperty(ref _sessionText, value); }
    public string HealthWarning { get => _healthWarning; private set => SetProperty(ref _healthWarning, value); }
    public bool ClipBusy { get => _clipBusy; private set { SetProperty(ref _clipBusy, value); RefreshFeatureCommands(); } }
    public bool IsRecording { get => _isRecording; private set { if (SetProperty(ref _isRecording, value)) { RefreshFeatureCommands(); } } }
    public bool IsClipPlaying { get => _isClipPlaying; private set { if (SetProperty(ref _isClipPlaying, value)) { OnPropertyChanged(nameof(PlayPauseText)); RefreshFeatureCommands(); } } }
    public string PlayPauseText => IsClipPlaying ? "Pause" : "Play";
    public double ClipPosition
    {
        get => _clipPosition;
        set
        {
            var position = Math.Clamp(value, 0, ClipDuration);
            if (SetProperty(ref _clipPosition, position) && _clipPlayer is not null &&
                Math.Abs(_clipPlayer.PositionSeconds - position) > .35)
                _clipPlayer.PositionSeconds = position;
            OnPropertyChanged(nameof(ClipTimeText));
        }
    }
    public double ClipDuration { get => _clipDuration; private set { SetProperty(ref _clipDuration, value); OnPropertyChanged(nameof(ClipTimeText)); OnPropertyChanged(nameof(HasClip)); } }
    public bool HasClip => ClipDuration > 0;
    public string ClipTimeText => $"{FormatClipTime(ClipPosition)} / {FormatClipTime(ClipDuration)}";

    private void InitializeFeatures()
    {
        ExportProfilesCommand = new(() => ExportProfiles(false));
        ExportSelectedProfileCommand = new(() => ExportProfiles(true));
        ImportProfilesCommand = new(ImportProfiles);
        StartRecordingCommand = new(StartRecording, () => IsRunning && !IsRecording && !IsRecordingVoice && !ClipBusy);
        StopRecordingCommand = new(StopRecording, () => IsRecording);
        PlayPauseClipCommand = new(TogglePlayback, () => _lastClip is not null && !IsRecording);
        ReplayClipCommand = new(ReplayClip, () => _lastClip is not null && !IsRecording);
        RewindClipCommand = new(RewindClip, () => _lastClip is not null && !IsRecording);
        SaveClipCommand = new(SaveClip, () => _lastClip is not null && _diagnosisClip && !ClipBusy);
        DeleteClipCommand = new(DeleteClip, () => _lastClip is not null && !ClipBusy);
        InitializeTuning();
        InitializeOnlyMyVoice();
        _featureTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(200) };
        _featureTimer.Tick += FeatureTick;
    }

    private void LoadFeatureSettings(AppSettings settings)
    {
        _speakingTrayEnabled = settings.SpeakingTrayEnabled;
        _muteReminderEnabled = settings.MuteReminderEnabled;
        _pushToTalkSoundsEnabled = settings.PushToTalkSoundsEnabled;
        _healthWarningsEnabled = settings.HealthWarningsEnabled;
        foreach (var name in new[] { nameof(SpeakingTrayEnabled), nameof(MuteReminderEnabled), nameof(PushToTalkSoundsEnabled), nameof(HealthWarningsEnabled) })
            OnPropertyChanged(name);
    }

    private void ExportProfiles(bool selectedOnly)
    {
        try
        {
            if (selectedOnly && SelectedProfile is null) { FeatureStatus = "Choose a profile first."; return; }
            var dialog = new SaveFileDialog { Filter = "Muted profiles (*.json)|*.json", FileName = "Muted-profiles.json" };
            if (dialog.ShowDialog() != true) return;
            File.WriteAllText(dialog.FileName, ProfileExchange.Export(selectedOnly ? new[] { SelectedProfile! } : Profiles));
            FeatureStatus = "Saved, without your devices.";
        }
        catch (Exception exception) { FeatureStatus = "It could not be saved: " + exception.Message; }
    }

    private void ImportProfiles()
    {
        try
        {
            var dialog = new OpenFileDialog { Filter = "Muted profiles (*.json)|*.json" };
            if (dialog.ShowDialog() != true) return;
            if (new FileInfo(dialog.FileName).Length > 256_000) throw new InvalidDataException("Profile file is too large.");
            var imported = ProfileExchange.Import(File.ReadAllText(dialog.FileName));
            if (Profiles.Count + imported.Length > AppSettings.MaximumProfiles)
                throw new InvalidDataException("Muted keeps 20 profiles at most. Delete some first.");
            foreach (var profile in imported)
            {
                var name = profile.Name;
                var suffix = 2;
                while (Profiles.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                    name = profile.Name[..Math.Min(profile.Name.Length, 32)] + $" ({suffix++})";
                Profiles.Add(profile with { Name = name });
            }
            SelectedProfile = Profiles.Last();
            OnPropertyChanged(nameof(Profiles));
            SaveProfileCommand.RaiseCanExecuteChanged();
            QueueSave();
            FeatureStatus = imported.Length == 1
                ? "1 profile added. Choose it in the list to use it."
                : $"{imported.Length} profiles added. Choose one in the list to use it.";
        }
        catch (Exception exception) { FeatureStatus = "It could not be added: " + exception.Message; }
    }

    private string PlaybackDeviceId()
    {
        var device = SelectedMonitor ?? OutputDevices.FirstOrDefault(d => d.IsDefault &&
            !WasapiDeviceCatalog.IsLikelyVirtualCable(d.Name) && d.Id != SelectedOutput?.Id);
        if (device is null || device.Id == SelectedOutput?.Id || WasapiDeviceCatalog.IsLikelyVirtualCable(device.Name))
            throw new InvalidOperationException("Choose your headphones under Settings, Devices first.");
        return device.Id;
    }

    private void StartRecording()
    {
        if (!IsRunning || IsRecording || ClipBusy) return;
        DeleteClip();
        try
        {
            _recordingBuffer = new AudioClipBuffer(120);
            _engine.BeginClip(_recordingBuffer, new AudioClipBuffer(120));
            _recordingStarted = Stopwatch.GetTimestamp();
            _recordingTime = FormatClipTime(0);
            IsRecording = true;
            FeatureStatus = "Two minutes at most.";
        }
        catch (Exception exception) { _recordingBuffer = null; IsRecording = false; FeatureStatus = exception.Message; }
    }

    private void StopRecording()
    {
        if (!IsRecording) return;
        _lastClip = _engine.EndClip();
        _lastRawClip = _engine.EndRawClip();
        _recordingBuffer = null;
        IsRecording = false;
        _diagnosisClip = _lastClip.Length > 0;
        ClipDuration = _lastClip.Length / 48_000d;
        ClipPosition = 0;
        FeatureStatus = _lastClip.Length == 0 ? "Nothing was recorded." : "Save it before and after, below, to hear what Muted takes away.";
        RefreshFeatureCommands();
    }

    private void EnsurePlayer()
    {
        if (_clipPlayer is not null || _lastClip is null) return;
        _clipPlayer = new RecordedClipPlayer(_lastClip, PlaybackDeviceId());
        ClipDuration = _clipPlayer.DurationSeconds;
    }

    private void TogglePlayback()
    {
        try
        {
            EnsurePlayer();
            if (_clipPlayer is null) return;
            if (_clipPlayer.IsPlaying) PausePlayback();
            else StartPlayback(restart: false);
        }
        catch (Exception exception) { EndPlaybackMute(); FeatureStatus = "It could not be played: " + exception.Message; }
    }

    private void ReplayClip()
    {
        try { EnsurePlayer(); StartPlayback(restart: true); }
        catch (Exception exception) { EndPlaybackMute(); FeatureStatus = "It could not be played: " + exception.Message; }
    }

    private void RewindClip()
    {
        try
        {
            EnsurePlayer();
            if (_clipPlayer is null) return;
            _clipPlayer.PositionSeconds = Math.Max(0, _clipPlayer.PositionSeconds - 10);
            ClipPosition = _clipPlayer.PositionSeconds;
        }
        catch (Exception exception) { FeatureStatus = "It could not be played: " + exception.Message; }
    }

    private void StartPlayback(bool restart)
    {
        if (_clipPlayer is null) return;
        if (restart) _clipPlayer.Rewind();
        _previewMuted = true;
        RaiseMuteChanged();
        _clipPlayer.Play();
        IsClipPlaying = true;
        FeatureStatus = "Nobody hears you while it plays.";
    }

    private void PausePlayback()
    {
        _clipPlayer?.Pause();
        IsClipPlaying = false;
        EndPlaybackMute();
        FeatureStatus = string.Empty;
    }

    private void EndPlaybackMute()
    {
        if (!_previewMuted) return;
        _previewMuted = false;
        _suppressTalkCue = true;
        try { RaiseMuteChanged(); }
        finally { _suppressTalkCue = false; }
    }

    private void SaveClip()
    {
        if (_lastClip is null || !_diagnosisClip) return;
        try
        {
            var dialog = new SaveFileDialog { Filter = "WAV audio (*.wav)|*.wav", FileName = "Muted-bug-report.wav" };
            if (dialog.ShowDialog() != true) return;
            File.WriteAllBytes(dialog.FileName, LocalAudioPlayer.WaveBytes(_lastClip));
            FeatureStatus = "Saved. The file stays there until you delete it.";
        }
        catch (Exception exception) { FeatureStatus = "It could not be saved: " + exception.Message; }
    }

    private void DeleteClip()
    {
        _clipPlayer?.Dispose();
        _clipPlayer = null;
        EndPlaybackMute();
        if (_lastClip is not null) Array.Clear(_lastClip);
        _lastClip = null;
        if (_lastRawClip is not null) Array.Clear(_lastRawClip);
        _lastRawClip = null;
        _diagnosisClip = false;
        ClipPosition = 0;
        ClipDuration = 0;
        IsClipPlaying = false;
        FeatureStatus = "The test is deleted.";
        RefreshFeatureCommands();
    }

    private void FeatureEngineChanged()
    {
        if (_featureTimer is null || Volatile.Read(ref _disposed) != 0) return;
        if (IsRunning)
        {
            _feedback.Start(_feedbackClock.Elapsed.TotalSeconds);
            _featureTimer.Start();
            _lastTalkOpen = !IsEffectivelyMuted;
        }
        else
        {
            _featureTimer.Stop();
            TraySpeaking = false;
            OverlaySpeaking = false;
            HealthWarning = string.Empty;
            if (IsRecording) StopRecording();
            PausePlayback();
        }
        TuningEngineChanged();
        GrowthEngineChanged();
        UpdateSessionText();
        RefreshFeatureCommands();
    }

    private void RefreshFeatureCommands()
    {
        StartRecordingCommand?.RaiseCanExecuteChanged(); StopRecordingCommand?.RaiseCanExecuteChanged();
        PlayPauseClipCommand?.RaiseCanExecuteChanged(); ReplayClipCommand?.RaiseCanExecuteChanged(); RewindClipCommand?.RaiseCanExecuteChanged();
        SaveClipCommand?.RaiseCanExecuteChanged(); DeleteClipCommand?.RaiseCanExecuteChanged();
        SaveComparisonCommand?.RaiseCanExecuteChanged();
        RefreshTuningCommands();
    }

    private void FeatureTick(object? sender, EventArgs args)
    {
        var metrics = _engine.Metrics;
        TuningTick();
        GrowthTick();
        if (IsRecording)
        {
            var elapsed = Stopwatch.GetElapsedTime(_recordingStarted).TotalSeconds;
            _recordingTime = FormatClipTime(elapsed);
            OnPropertyChanged(nameof(VoiceTestStateText));
            FeatureStatus = IsEffectivelyMuted ? "Your microphone is muted, so this records silence." : "Two minutes at most.";
            if (_recordingBuffer?.Complete == true) { StopRecording(); FeatureStatus = "It stopped by itself after two minutes."; }
        }
        if (_clipPlayer is not null)
        {
            ClipPosition = _clipPlayer.PositionSeconds;
            if (IsClipPlaying && !_clipPlayer.IsPlaying)
            {
                IsClipPlaying = false;
                EndPlaybackMute();
                FeatureStatus = string.Empty;
            }
        }
        var feedback = _feedback.Update(_feedbackClock.Elapsed.TotalSeconds, metrics,
            IsMuted && !_previewMuted, IsEffectivelyMuted, MuteReminderEnabled, HealthWarningsEnabled);
        TraySpeaking = SpeakingTrayEnabled && feedback.Speaking;
        OverlaySpeaking = feedback.Speaking;
        if (feedback.RemindMute)
        {
            NotificationRequested?.Invoke(this, "You are speaking while Muted's microphone is muted.");
        }
        HealthWarning = feedback.Unhealthy ?
            "Your PC is too busy for the sound right now. Close something heavy, or give Muted a bigger buffer in Settings, Devices." : string.Empty;
        if (feedback.NotifyHealth)
        {
            NotificationRequested?.Invoke(this, HealthWarning);
        }
        UpdateSessionText();
    }

    private void UpdateSessionText()
    {
        var stats = _engine.Session;
        SessionText = stats.Seconds < 1
            ? NothingCounted
            : $"{(IsRunning ? "Since you started" : "Last time")}: {FormatDuration(stats.Seconds)}, " +
              $"{FormatDuration(stats.SpeakingSeconds)} of it talking, {stats.AverageNoiseReductionDb:0} dB of noise removed on average. " +
              $"Loudest moment {FormatDecibels(stats.PeakInput)}, held back {stats.LimiterEvents} times.";
    }

    private void UpdateTalkCue()
    {
        var open = !IsEffectivelyMuted;
        var changed = open != _lastTalkOpen;
        _lastTalkOpen = open;
        if (changed && IsRunning && IsPushToTalkArmed && PushToTalkSoundsEnabled && !_previewMuted &&
            !_suppressTalkCue && !ClipBusy && !_cuePlaying)
            _ = PlayCueAsync(open);
    }
    private async Task PlayCueAsync(bool open)
    {
        _cuePlaying = true;
        try { await LocalAudioPlayer.PlayAsync(LocalAudioPlayer.Cue(open), PlaybackDeviceId(), _featureLifetime.Token); }
        catch (OperationCanceledException) { }
        catch (Exception exception) { FeatureStatus = "The push-to-talk click could not be played: " + exception.Message; }
        finally { _cuePlaying = false; }
    }
    private void DisposeFeatures()
    {
        _featureTimer.Stop();
        _featureTimer.Tick -= FeatureTick;
        _featureLifetime.Cancel();
        _engine.EndClip();
        _engine.EndRawClip();
        DeleteClip();
    }

    private static string FormatClipTime(double seconds) => TimeSpan.FromSeconds(Math.Max(0, seconds)).ToString(seconds >= 3600 ? @"hh\:mm\:ss" : @"mm\:ss");
}
