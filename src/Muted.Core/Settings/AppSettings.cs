using Muted.Core.Audio;
using Muted.Core.Dsp;

namespace Muted.Core.Settings;

public enum AppTheme
{
    System,
    Dark,
    Light
}

public enum UpdateChannel
{
    Stable,
    Beta
}

public enum OverlayPosition
{
    TopLeft,
    TopCenter,
    TopRight,
    BottomLeft,
    BottomRight
}

public sealed record AppSettings
{
    public const int CurrentSchemaVersion = 8;
    public const int MaximumProfiles = 20;
    public const float SmallestOverlay = 0.5f;
    public const float LargestOverlay = 1.5f;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public string? InputDeviceId { get; init; }
    public string? OutputDeviceId { get; init; }
    public bool FollowDefaultInput { get; init; }
    public bool SuppressionEnabled { get; init; } = true;
    public float WetMix { get; init; } = 1f;
    public bool VoiceGateEnabled { get; init; }
    public float VoiceThreshold { get; init; } = 0.55f;
    public int VoiceHoldMilliseconds { get; init; } = 250;
    public float InputGain { get; init; } = 1f;
    public float OutputGain { get; init; } = 1f;
    public bool HighPassEnabled { get; init; }
    public float HighPassFrequency { get; init; } = 80f;

    /// <summary>What Muted is used for; decides which models clean your voice.</summary>
    public SoundMode Mode { get; init; } = SoundMode.Everyday;

    /// <summary>Only the basics and the lightest models, for a PC that can hardly keep up.</summary>
    public bool MinimalMode { get; init; }

    /// <summary>The mode while <see cref="MinimalMode"/> is on, so <see cref="Mode"/> stays what it was.</summary>
    public SoundMode MinimalSoundMode { get; init; } = SoundMode.Game;

    /// <summary>Off means only the small standard noise removal, for a very slow PC.</summary>
    public bool StudioVoice { get; init; } = true;

    /// <summary>Keeps a faint room sound under Studio Voice instead of dead silence.</summary>
    public bool StudioRoomTone { get; init; } = true;

    public bool AutoGainEnabled { get; init; } = true;
    public float AutoGainTargetDb { get; init; } = -18f;
    public bool EchoCancellationEnabled { get; init; }
    public string? EchoReferenceDeviceId { get; init; }
    public float EchoStrength { get; init; } = 0.5f;
    public bool VoiceCharacterEnabled { get; init; }
    public float Warmth { get; init; } = 0.6f;
    public float Proximity { get; init; } = 0.5f;
    public float Smoothness { get; init; } = 0.6f;
    public float Compression { get; init; } = 0.5f;
    public float Saturation { get; init; } = 0.3f;
    public bool ShoutGuardEnabled { get; init; }
    public float ShoutThresholdDb { get; init; } = -6f;
    public ShoutGuardMode ShoutGuardMode { get; init; } = ShoutGuardMode.Silence;

    /// <summary>Holds other voices back once "Tune to my voice" has learned yours.</summary>
    public bool OnlyMyVoice { get; init; }

    /// <summary>0 lenient .. 1 strict: how much like you a voice must sound to get through.</summary>
    public float SpeakerStrictness { get; init; } = 0.5f;

    /// <summary>Your voice embedding, Base64. Describes how you sound, not what you said.</summary>
    public string? VoiceProfile { get; init; }

    /// <summary>The microphone the voice sample for Meeting was recorded on.</summary>
    public string? VoiceSampleDeviceId { get; init; }
    public bool MonitorEnabled { get; init; }
    public string? MonitorDeviceId { get; init; }
    public float MonitorVolume { get; init; } = 0.6f;
    public int TargetLatencyMilliseconds { get; init; } = 40;
    public bool StartWithWindows { get; init; }
    public bool StartMinimized { get; init; }
    public bool MinimizeToTray { get; init; } = true;
    public bool AutoRecoverDevices { get; init; } = true;

    /// <summary>
    /// An output the user marked as a virtual cable although Muted does not know its name.
    /// </summary>
    public string? TrustedOutputDeviceId { get; init; }
    public bool StartMuted { get; init; }
    public bool WasRunningOnExit { get; init; }

    /// <summary>Uses the Muted dark palette by default; existing theme preferences are preserved.</summary>
    public AppTheme Theme { get; init; } = AppTheme.Dark;

    /// <summary>
    /// Trades Muted's purple for whatever highlight colour Windows is set to. Off by
    /// default, because the accent is the one place the app's own colour shows.
    /// </summary>
    public bool UseSystemAccentColor { get; init; }
    public bool CompactMode { get; init; }

    public bool SpeakingTrayEnabled { get; init; } = true;
    public bool MuteReminderEnabled { get; init; } = true;
    public bool PushToTalkSoundsEnabled { get; init; }
    public bool HealthWarningsEnabled { get; init; } = true;
    public UpdateChannel UpdateChannel { get; init; } = UpdateChannel.Stable;
    public string? SkippedUpdateVersion { get; init; }
    public string? ActiveProfileId { get; init; }
    public IReadOnlyList<HotkeyBinding> Hotkeys { get; init; } = HotkeyBinding.CreateDefaults();
    public IReadOnlyList<AudioProfile> Profiles { get; init; } = [];

    /// <summary>
    /// True once the first-start guide was finished or skipped. Settings from before
    /// the guide existed count as set up when they already point at an output.
    /// </summary>
    public bool SetupCompleted { get; init; }

    /// <summary>The edition of the tour that was last shown or skipped; 0 is none.</summary>
    public int TourSeen { get; init; }

    /// <summary>A small always-on-top dot that shows mute and speaking, also over full-screen games.</summary>
    public bool OverlayEnabled { get; init; }
    public OverlayPosition OverlayPosition { get; init; } = OverlayPosition.TopCenter;

    /// <summary>How big the one over a game is; 1 is the normal size.</summary>
    public float OverlaySize { get; init; } = 1f;

    /// <summary>Applies a profile while a listed program runs.</summary>
    public bool AutoProfileEnabled { get; init; }
    public IReadOnlyList<AutoProfileRule> AutoProfileRules { get; init; } = [];

    public LifetimeStatistics Lifetime { get; init; } = new();

    /// <summary>
    /// Cleans what you hear: a second pipeline from a capture device (usually the
    /// recording side of a second cable your call app plays into) to your headphones.
    /// </summary>
    public bool ListeningEnabled { get; init; }
    public string? ListeningInputDeviceId { get; init; }
    public string? ListeningOutputDeviceId { get; init; }
    public float ListeningStrength { get; init; } = 1f;

    public AppSettings Normalize() => (SchemaVersion < 8 ? WithModes() : this).NormalizeValues();

    private AppSettings NormalizeValues()
    {
        var profiles = (Profiles ?? [])
            .Where(profile => profile is not null)
            .Select(profile => (SchemaVersion < 5 ? profile with
            {
                EchoCancellationEnabled = EchoCancellationEnabled,
                EchoReferenceDeviceId = EchoReferenceDeviceId,
                EchoStrength = EchoStrength
            } : profile).Normalize())
            .DistinctBy(profile => profile.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();

        // A name belongs to one profile. Older files could hold two "Meeting" profiles, one
        // from the defaults and one from the preset button.
        var merged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        profiles = MergeSameNames(profiles, ActiveProfileId, merged).Take(MaximumProfiles).ToList();

        if (profiles.Count == 0)
        {
            profiles.Add((AudioProfile.CreateDefault() with
            {
                InputDeviceId = InputDeviceId,
                OutputDeviceId = OutputDeviceId,
                Mode = Mode,
                StudioVoice = StudioVoice,
                SuppressionEnabled = SuppressionEnabled,
                WetMix = WetMix,
                VoiceGateEnabled = VoiceGateEnabled,
                VoiceThreshold = VoiceThreshold,
                VoiceHoldMilliseconds = VoiceHoldMilliseconds,
                InputGain = InputGain,
                OutputGain = OutputGain,
                HighPassEnabled = HighPassEnabled,
                HighPassFrequency = HighPassFrequency,
                AutoGainEnabled = AutoGainEnabled,
                AutoGainTargetDb = AutoGainTargetDb,
                EchoCancellationEnabled = EchoCancellationEnabled,
                EchoReferenceDeviceId = EchoReferenceDeviceId,
                EchoStrength = EchoStrength,
                VoiceCharacterEnabled = VoiceCharacterEnabled,
                Warmth = Warmth,
                Proximity = Proximity,
                Smoothness = Smoothness,
                Compression = Compression,
                Saturation = Saturation,
                ShoutGuardEnabled = ShoutGuardEnabled,
                ShoutThresholdDb = ShoutThresholdDb,
                ShoutGuardMode = ShoutGuardMode
            }).Normalize());
        }

        var requestedActiveId = ActiveProfileId is not null && merged.TryGetValue(ActiveProfileId, out var keptId)
            ? keptId
            : ActiveProfileId;
        var activeProfileId = profiles.Any(profile =>
                string.Equals(profile.Id, requestedActiveId, StringComparison.OrdinalIgnoreCase))
            ? requestedActiveId
            : profiles[0].Id;

        // Schema 4 rebuilt the palette around one violet. A settings file older than
        // that predates the change, so the Windows accent override is cleared once and
        // the new colours actually get seen; turning it back on is a click away.
        var useSystemAccentColor = SchemaVersion >= 4 && UseSystemAccentColor;

        var profileIds = profiles.Select(profile => profile.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rules = (AutoProfileRules ?? [])
            .Where(rule => rule is not null)
            .Select(rule => rule.Normalize())
            .Select(rule => merged.TryGetValue(rule.ProfileId, out var kept) ? rule with { ProfileId = kept } : rule)
            .Where(rule => rule.ProcessName.Length > 0 && profileIds.Contains(rule.ProfileId))
            .DistinctBy(rule => rule.ProcessName, StringComparer.Ordinal)
            .Take(AutoProfileRule.MaximumRules)
            .ToArray();

        return this with
        {
            SchemaVersion = CurrentSchemaVersion,
            SetupCompleted = SetupCompleted || (SchemaVersion < 6 && !string.IsNullOrWhiteSpace(OutputDeviceId)),
            OverlayPosition = Enum.IsDefined(OverlayPosition) ? OverlayPosition : OverlayPosition.TopCenter,
            OverlaySize = float.IsFinite(OverlaySize) ? Math.Clamp(OverlaySize, SmallestOverlay, LargestOverlay) : 1f,
            AutoProfileRules = rules,
            Lifetime = (Lifetime ?? new LifetimeStatistics()).Normalize(),
            ListeningStrength = float.IsFinite(ListeningStrength) ? Math.Clamp(ListeningStrength, 0f, 1f) : 1f,
            UseSystemAccentColor = useSystemAccentColor,
            WetMix = Math.Clamp(WetMix, 0f, 1f),
            VoiceThreshold = Math.Clamp(VoiceThreshold, 0.05f, 0.99f),
            VoiceHoldMilliseconds = Math.Clamp(VoiceHoldMilliseconds, 0, 2_000),
            InputGain = Math.Clamp(InputGain, 0.25f, 4f),
            OutputGain = Math.Clamp(OutputGain, 0.25f, 4f),
            HighPassFrequency = Math.Clamp(HighPassFrequency, 40f, 200f),
            AutoGainTargetDb = Math.Clamp(AutoGainTargetDb, -30f, -6f),
            EchoStrength = Math.Clamp(EchoStrength, 0f, 1f),
            Warmth = Amount(Warmth),
            Proximity = Amount(Proximity),
            Smoothness = Amount(Smoothness),
            Compression = Amount(Compression),
            Saturation = Amount(Saturation),
            ShoutThresholdDb = float.IsFinite(ShoutThresholdDb)
                ? Math.Clamp(ShoutThresholdDb, ShoutGuard.MinimumThresholdDb, ShoutGuard.MaximumThresholdDb)
                : -6f,
            ShoutGuardMode = Enum.IsDefined(ShoutGuardMode) ? ShoutGuardMode : ShoutGuardMode.Silence,
            Mode = Mode.OrEveryday(),
            MinimalSoundMode = MinimalSoundMode == SoundMode.Everyday ? SoundMode.Everyday : SoundMode.Game,
            MonitorVolume = Math.Clamp(MonitorVolume, 0f, 1f),
            TargetLatencyMilliseconds = Math.Clamp(TargetLatencyMilliseconds, 20, 100),
            Theme = Enum.IsDefined(Theme) ? Theme : AppTheme.System,
            UpdateChannel = Enum.IsDefined(UpdateChannel) ? UpdateChannel : UpdateChannel.Stable,
            ActiveProfileId = activeProfileId,
            Hotkeys = HotkeyBinding.Complete(Hotkeys),
            Profiles = profiles
        };
    }

    /// <summary>
    /// Settings from before Game, Everyday and Meeting. Everyone gets the AI cleaner, and the
    /// gate goes off: it was there for the noise the old cleaner left, and it could clip words.
    /// </summary>
    private AppSettings WithModes()
    {
        var profiles = (Profiles ?? [])
            .Where(profile => profile is not null && !IsUnusedStarter(profile))
            .Select(profile => profile with
            {
                Mode = IsNamed(profile, "gaming") ? SoundMode.Game : SoundMode.Everyday,
                StudioVoice = true,
                VoiceGateEnabled = false,
                AutoGainEnabled = profile.AutoGainEnabled || !HasOwnLevels(profile.InputGain, profile.OutputGain)
            })
            .ToArray();

        return this with
        {
            Mode = profiles.FirstOrDefault(profile => IsActive(profile))?.Mode ?? SoundMode.Everyday,
            StudioVoice = true,
            VoiceGateEnabled = false,
            AutoGainEnabled = AutoGainEnabled || !HasOwnLevels(InputGain, OutputGain),
            Profiles = profiles
        };
    }

    private static bool HasOwnLevels(float inputGain, float outputGain) =>
        Math.Abs(inputGain - 1f) > 0.001f || Math.Abs(outputGain - 1f) > 0.001f;

    private bool IsActive(AudioProfile profile) =>
        string.Equals(profile.Id, ActiveProfileId, StringComparison.OrdinalIgnoreCase);

    /// <summary>The profile a starter name or its preset button made.</summary>
    private static bool IsNamed(AudioProfile profile, string id) =>
        string.Equals(profile.Id, id, StringComparison.OrdinalIgnoreCase)
        || string.Equals(profile.Id, "preset-" + id, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Every install used to come with Balanced, Meeting and Gaming. The last two would now
    /// share their name with a mode that does something else, so the ones nobody changed, uses
    /// or points a program at go away.
    /// </summary>
    private bool IsUnusedStarter(AudioProfile profile) =>
        !IsActive(profile)
        && !(AutoProfileRules ?? []).Any(rule => string.Equals(rule?.ProfileId, profile.Id, StringComparison.OrdinalIgnoreCase))
        && Starters.Contains(profile with { InputDeviceId = null, OutputDeviceId = null, EchoReferenceDeviceId = null });

    private static readonly AudioProfile[] Starters =
    [
        Starter("balanced", "Balanced", 0.55f, 250, false),
        Starter("meeting", "Meeting", 0.42f, 400, true) with { AutoGainEnabled = true },
        Starter("gaming", "Gaming", 0.68f, 160, true)
    ];

    private static AudioProfile Starter(string id, string name, float threshold, int hold, bool highPass) => new()
    {
        Id = id,
        Name = name,
        VoiceGateEnabled = true,
        VoiceThreshold = threshold,
        VoiceHoldMilliseconds = hold,
        HighPassEnabled = highPass,
        AutoGainEnabled = false
    };

    /// <summary>
    /// Keeps one profile for every name. The one you are using stays, so what you hear does
    /// not change; otherwise the preset profile wins over a plain one, otherwise the first.
    /// <paramref name="merged"/> maps every dropped id to the id that replaced it, so the
    /// active profile and the program rules keep pointing at a profile that exists.
    /// </summary>
    private static List<AudioProfile> MergeSameNames(
        IEnumerable<AudioProfile> profiles,
        string? activeProfileId,
        Dictionary<string, string> merged)
    {
        var kept = new List<AudioProfile>();
        foreach (var group in profiles.GroupBy(profile => profile.Name.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            var members = group.ToList();
            var keep = members.FirstOrDefault(profile => string.Equals(profile.Id, activeProfileId, StringComparison.OrdinalIgnoreCase))
                       ?? members.FirstOrDefault(profile => profile.Id.StartsWith("preset-", StringComparison.OrdinalIgnoreCase))
                       ?? members[0];
            foreach (var other in members.Where(profile => !ReferenceEquals(profile, keep)))
            {
                merged[other.Id] = keep.Id;
            }

            kept.Add(keep);
        }

        return kept;
    }

    private static float Amount(float value) => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;
}
