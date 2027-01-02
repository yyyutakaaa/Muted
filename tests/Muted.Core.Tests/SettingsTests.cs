using Muted.Core.Audio;
using Muted.Core.Settings;

namespace Muted.Core.Tests;

public sealed class SettingsTests
{
    [Theory]
    [InlineData(0.7f, 0.7f)]
    [InlineData(0f, 0.5f)]
    [InlineData(9f, 1.5f)]
    [InlineData(float.NaN, 1f)]
    public void TheIndicatorOverAGameStaysVisibleAndOutOfTheWay(float saved, float used) =>
        Assert.Equal(used, new AppSettings { OverlaySize = saved }.Normalize().OverlaySize);

    [Fact]
    public void StudioVoice_CanBeSwitchedOffAndStaysOff()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new AppSettings { StudioVoice = false });

        Assert.False(System.Text.Json.JsonSerializer.Deserialize<AppSettings>(json)!.Normalize().StudioVoice);
    }

    [Fact]
    public void MinimalMode_IsOffUnlessYouChooseIt()
    {
        var old = System.Text.Json.JsonSerializer.Deserialize<AppSettings>("{\"SchemaVersion\":8,\"Mode\":3}")!.Normalize();

        Assert.False(old.MinimalMode);
        Assert.Equal(SoundMode.Meeting, old.Mode);
        Assert.Equal(SoundMode.Game, old.MinimalSoundMode);
    }

    [Theory]
    [InlineData(SoundMode.Game, SoundMode.Game)]
    [InlineData(SoundMode.Everyday, SoundMode.Everyday)]
    [InlineData(SoundMode.Meeting, SoundMode.Game)]
    [InlineData((SoundMode)99, SoundMode.Game)]
    public void MinimalMode_HasNoMeeting(SoundMode saved, SoundMode used) =>
        Assert.Equal(used, new AppSettings { MinimalSoundMode = saved }.Normalize().MinimalSoundMode);

    [Theory]
    [InlineData(SoundMode.Game, false)]
    [InlineData(SoundMode.Everyday, true)]
    public void MinimalMode_CleansWithTheLightestModels(SoundMode mode, bool withModel)
    {
        var options = new SuppressionOptions(
            WetMix: 0.5f,
            IsMuted: true,
            AutoGainEnabled: true,
            Character: new VoiceCharacterOptions(Enabled: true),
            ShoutGuard: new ShoutGuardOptions(Enabled: true),
            StudioVoice: true,
            StudioModel: StudioModel.DpdfNet8,
            OnlyMyVoice: true,
            Meeting: true).Minimal(mode).Normalize();

        Assert.Equal(withModel, options.StudioVoice);
        Assert.Equal(StudioModel.DpdfNet2, options.StudioModel);
        Assert.Equal(1f, options.WetMix);
        Assert.False(options.Meeting || options.OnlyMyVoice || options.Character!.Enabled || options.ShoutGuard!.Enabled);

        // The basics stay as they were.
        Assert.True(options.Enabled && options.IsMuted && options.AutoGainEnabled);
    }

    [Fact]
    public void UnknownModelFallsBackInsteadOfThrowing() =>
        Assert.Equal(StudioModel.DpdfNet2, new SuppressionOptions(StudioModel: (StudioModel)99).Normalize().StudioModel);

    [Fact]
    public void FieldsMutedNoLongerHas_AreIgnored()
    {
        // The model, the step-down switch, the limiter switch and an old tuning mode.
        var loaded = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(
            "{\"SchemaVersion\":7,\"StudioVoice\":true,\"StudioModel\":0,\"StudioAutoStepDown\":false," +
            "\"LimiterEnabled\":false,\"TuningMode\":1,\"InputGain\":1.2}")!.Normalize();

        Assert.True(loaded.StudioVoice);
        Assert.Equal(1.2f, loaded.InputGain);
    }

    private static AudioProfile Profile(string id, string name, float threshold = 0.42f) =>
        new() { Id = id, Name = name, VoiceThreshold = threshold };

    [Fact]
    public void Normalize_KeepsOneProfilePerName()
    {
        // The saved file of a real user: the defaults plus the preset buttons.
        var settings = new AppSettings
        {
            ActiveProfileId = "preset-natural",
            Profiles =
            [
                Profile("balanced", "Balanced"),
                Profile("meeting", "Meeting"),
                Profile("gaming", "Gaming"),
                Profile("preset-meeting", "Meeting", 0.5f),
                Profile("preset-natural", "Natural"),
                Profile("preset-gaming", "gaming", 0.7f)
            ]
        }.Normalize();

        Assert.Equal(["Balanced", "Meeting", "Gaming", "Natural"], settings.Profiles.Select(p => p.Name.Trim()).Select(n => char.ToUpper(n[0]) + n[1..].ToLowerInvariant()).ToArray());
        Assert.Equal(settings.Profiles.Count, settings.Profiles.Select(p => p.Name.ToLowerInvariant()).Distinct().Count());

        // Nobody picked the one in use, so the preset profile wins over the plain default.
        Assert.Equal(0.5f, settings.Profiles.Single(p => p.Name == "Meeting").VoiceThreshold);
        Assert.Equal("preset-natural", settings.ActiveProfileId);
    }

    [Fact]
    public void Normalize_KeepsTheProfileThatIsInUse_AndFollowsReferencesToTheOneThatWasDropped()
    {
        var settings = new AppSettings
        {
            ActiveProfileId = "meeting",
            AutoProfileEnabled = true,
            AutoProfileRules =
            [
                new AutoProfileRule { ProcessName = "teams", ProfileId = "preset-meeting" },
                new AutoProfileRule { ProcessName = "zoom", ProfileId = "meeting" }
            ],
            Profiles = [Profile("meeting", "Meeting", 0.3f), Profile("preset-meeting", "Meeting", 0.5f), Profile("gaming", "Gaming")]
        }.Normalize();

        // What you are hearing now does not change.
        var meeting = settings.Profiles.Single(p => p.Name == "Meeting");
        Assert.Equal("meeting", meeting.Id);
        Assert.Equal(0.3f, meeting.VoiceThreshold);
        Assert.Equal("meeting", settings.ActiveProfileId);

        // A rule that pointed at the dropped profile now points at the one that stayed.
        Assert.All(settings.AutoProfileRules, rule => Assert.Equal("meeting", rule.ProfileId));
        Assert.Equal(2, settings.AutoProfileRules.Count);
    }

    [Fact]
    public void Normalize_FollowsTheActiveProfileWhenItWasTheDroppedOne()
    {
        var settings = new AppSettings
        {
            ActiveProfileId = "gaming",
            Profiles = [Profile("balanced", "Balanced"), Profile("gaming", "Gaming"), Profile("preset-gaming", "Gaming", 0.7f)]
        }.Normalize();

        // The active one is the one that stays, because you were using it.
        Assert.Equal("gaming", settings.ActiveProfileId);
        Assert.DoesNotContain(settings.Profiles, p => p.Id == "preset-gaming");
    }

    [Fact]
    public void Normalize_LeavesDistinctProfilesAlone()
    {
        AudioProfile[] profiles = [Profile("a", "One"), Profile("b", "Two"), Profile("c", "Three")];
        var settings = new AppSettings { Profiles = profiles }.Normalize();

        Assert.Equal(profiles.Select(p => p.Id), settings.Profiles.Select(p => p.Id));
    }

    [Fact]
    public void Normalize_ClampsUnsafeValues()
    {
        var settings = new AppSettings
        {
            SchemaVersion = -1,
            WetMix = 5,
            VoiceThreshold = -2,
            VoiceHoldMilliseconds = 99_000,
            TargetLatencyMilliseconds = 1
        };

        var normalized = settings.Normalize();

        Assert.Equal(AppSettings.CurrentSchemaVersion, normalized.SchemaVersion);
        Assert.Equal(1f, normalized.WetMix);
        Assert.Equal(0.05f, normalized.VoiceThreshold);
        Assert.Equal(2_000, normalized.VoiceHoldMilliseconds);
        Assert.Equal(20, normalized.TargetLatencyMilliseconds);
    }

    [Fact]
    public void Normalize_MigratesLegacySettingsIntoProfiles()
    {
        var settings = new AppSettings
        {
            InputDeviceId = "microphone",
            OutputDeviceId = "cable",
            SuppressionEnabled = false,
            WetMix = 0.35f,
            VoiceGateEnabled = true,
            VoiceThreshold = 0.72f,
            VoiceHoldMilliseconds = 600
        };

        var normalized = settings.Normalize();

        var current = Assert.Single(normalized.Profiles);
        Assert.Equal(current.Id, normalized.ActiveProfileId);
        Assert.Equal("microphone", current.InputDeviceId);
        Assert.Equal("cable", current.OutputDeviceId);
        Assert.False(current.SuppressionEnabled);
        Assert.Equal(0.35f, current.WetMix);
        Assert.True(current.VoiceGateEnabled);
        Assert.Equal(0.72f, current.VoiceThreshold);
        Assert.Equal(600, current.VoiceHoldMilliseconds);
    }

    [Fact]
    public void Normalize_ClampsAndDeduplicatesProfiles()
    {
        var settings = new AppSettings
        {
            ActiveProfileId = "same",
            Profiles =
            [
                new AudioProfile
                {
                    Id = "same",
                    Name = "  My profile  ",
                    WetMix = -2,
                    VoiceThreshold = 8,
                    VoiceHoldMilliseconds = -10
                },
                new AudioProfile { Id = "same", Name = "Duplicate" }
            ]
        };

        var normalized = settings.Normalize();

        var profile = Assert.Single(normalized.Profiles);
        Assert.Equal("My profile", profile.Name);
        Assert.Equal(0f, profile.WetMix);
        Assert.Equal(0.99f, profile.VoiceThreshold);
        Assert.Equal(0, profile.VoiceHoldMilliseconds);
        Assert.Equal("same", normalized.ActiveProfileId);
    }

    [Fact]
    public void Normalize_ClampsTheProcessingChain()
    {
        var settings = new AppSettings
        {
            InputGain = 99,
            OutputGain = 0,
            HighPassFrequency = 5_000,
            AutoGainTargetDb = 40,
            MonitorVolume = 3,
            Theme = (AppTheme)42,
            UpdateChannel = (UpdateChannel)9
        };

        var normalized = settings.Normalize();

        Assert.Equal(4f, normalized.InputGain);
        Assert.Equal(0.25f, normalized.OutputGain);
        Assert.Equal(200f, normalized.HighPassFrequency);
        Assert.Equal(-6f, normalized.AutoGainTargetDb);
        Assert.Equal(1f, normalized.MonitorVolume);
        Assert.Equal(AppTheme.System, normalized.Theme);
        Assert.Equal(UpdateChannel.Stable, normalized.UpdateChannel);
    }

    [Fact]
    public void Normalize_ClearsTheWindowsAccentOverrideFromOlderSettings()
    {
        var older = new AppSettings { SchemaVersion = 3, UseSystemAccentColor = true };
        var current = new AppSettings { UseSystemAccentColor = true };

        Assert.False(older.Normalize().UseSystemAccentColor);
        Assert.True(current.Normalize().UseSystemAccentColor);
    }

    [Fact]
    public void Normalize_CarriesTheProcessingChainIntoTheFirstProfile()
    {
        var settings = new AppSettings
        {
            InputGain = 2f,
            HighPassEnabled = true,
            HighPassFrequency = 120f,
            AutoGainEnabled = false,
            AutoGainTargetDb = -12f
        };

        var profile = settings.Normalize().Profiles[0];

        Assert.Equal(2f, profile.InputGain);
        Assert.True(profile.HighPassEnabled);
        Assert.Equal(120f, profile.HighPassFrequency);
        Assert.False(profile.AutoGainEnabled);
        Assert.Equal(-12f, profile.AutoGainTargetDb);
    }

    [Fact]
    public void Normalize_FillsInEveryShortcut()
    {
        var settings = new AppSettings
        {
            Hotkeys =
            [
                new HotkeyBinding
                {
                    Action = HotkeyAction.PushToTalk,
                    VirtualKey = 118,
                    Modifiers = HotkeyModifiers.Control,
                    Enabled = true
                }
            ]
        };

        var normalized = settings.Normalize();

        Assert.Equal(Enum.GetValues<HotkeyAction>().Length, normalized.Hotkeys.Count);
        var pushToTalk = normalized.Hotkeys.Single(binding => binding.Action == HotkeyAction.PushToTalk);
        Assert.True(pushToTalk.IsAssigned);
        Assert.True(pushToTalk.IsHold);
        Assert.All(
            normalized.Hotkeys.Where(binding => binding.Action != HotkeyAction.PushToTalk),
            binding => Assert.False(binding.IsAssigned));
    }

    [Fact]
    public void Hotkey_WithoutAKeyCannotBeEnabled()
    {
        var binding = new HotkeyBinding
        {
            Action = HotkeyAction.ToggleMute,
            VirtualKey = 0,
            Enabled = true
        }.Normalize();

        Assert.False(binding.Enabled);
        Assert.False(binding.IsAssigned);
    }

    [Fact]
    public void Monitor_WithoutADeviceIsNotActive()
    {
        var monitor = new MonitorOptions(Enabled: true, DeviceId: null).Normalize();

        Assert.False(monitor.IsActive);
    }
}
