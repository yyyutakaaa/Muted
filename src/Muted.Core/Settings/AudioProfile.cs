using Muted.Core.Audio;
using Muted.Core.Dsp;

namespace Muted.Core.Settings;

public sealed record AudioProfile
{
    public const int MaximumNameLength = 40;

    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Name { get; init; } = "Profile";
    public string? InputDeviceId { get; init; }
    public string? OutputDeviceId { get; init; }

    /// <summary>Null in a profile from before the modes: applying it leaves the mode as it is.</summary>
    public SoundMode? Mode { get; init; }

    /// <summary>Null in a profile from before the modes, like <see cref="Mode"/>.</summary>
    public bool? StudioVoice { get; init; }
    public bool SuppressionEnabled { get; init; } = true;
    public float WetMix { get; init; } = 1f;
    public bool VoiceGateEnabled { get; init; }
    public float VoiceThreshold { get; init; } = 0.55f;
    public int VoiceHoldMilliseconds { get; init; } = 250;
    public float InputGain { get; init; } = 1f;
    public float OutputGain { get; init; } = 1f;
    public bool HighPassEnabled { get; init; }
    public float HighPassFrequency { get; init; } = 80f;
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

    public AudioProfile Normalize()
    {
        var normalizedName = string.IsNullOrWhiteSpace(Name) ? "Profile" : Name.Trim();
        if (normalizedName.Length > MaximumNameLength)
        {
            normalizedName = normalizedName[..MaximumNameLength];
        }

        return this with
        {
            Id = string.IsNullOrWhiteSpace(Id) ? Guid.NewGuid().ToString("N") : Id.Trim(),
            Name = normalizedName,
            Mode = Mode?.OrEveryday(),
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
            ShoutGuardMode = Enum.IsDefined(ShoutGuardMode) ? ShoutGuardMode : ShoutGuardMode.Silence
        };
    }

    private static float Amount(float value) => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;

    /// <summary>The one profile a new install starts with.</summary>
    public static AudioProfile CreateDefault() => new()
    {
        Id = "default",
        Name = "Default",
        Mode = SoundMode.Everyday,
        StudioVoice = true
    };
}
