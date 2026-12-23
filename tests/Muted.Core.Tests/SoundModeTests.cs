using System.Text.Json;
using Muted.Core.Audio;
using Muted.Core.Settings;

namespace Muted.Core.Tests;

/// <summary>Game, Everyday and Meeting, and how settings from before them become one of the three.</summary>
public sealed class SoundModeTests
{
    [Fact]
    public void EachModeHasItsOwnCleaner()
    {
        Assert.Equal(StudioModel.DpdfNet2, SoundMode.Game.Model());
        Assert.Equal(StudioModel.DpdfNet8, SoundMode.Everyday.Model());
        Assert.Equal(StudioModel.DpdfNet8, SoundMode.Meeting.Model());
    }

    [Fact]
    public void ANewInstallStartsOnEverydayWithTheAiCleanerAndNoGate()
    {
        var settings = new AppSettings().Normalize();

        Assert.Equal(SoundMode.Everyday, settings.Mode);
        Assert.True(settings.StudioVoice);
        Assert.False(settings.VoiceGateEnabled);
        Assert.True(settings.AutoGainEnabled);

        var profile = Assert.Single(settings.Profiles);
        Assert.Equal("Default", profile.Name);
        Assert.Equal(SoundMode.Everyday, profile.Mode);
        Assert.True(profile.StudioVoice);
        Assert.False(profile.VoiceGateEnabled);
        Assert.True(profile.AutoGainEnabled);
    }

    [Fact]
    public void TheChosenModeSurvivesSaving()
    {
        var json = JsonSerializer.Serialize(new AppSettings { Mode = SoundMode.Meeting }.Normalize());

        Assert.Equal(SoundMode.Meeting, JsonSerializer.Deserialize<AppSettings>(json)!.Normalize().Mode);
    }

    [Fact]
    public void AnUnknownModeBecomesEveryday()
    {
        var settings = new AppSettings
        {
            Mode = (SoundMode)9,
            Profiles = [new AudioProfile { Id = "a", Name = "A", Mode = (SoundMode)9 }]
        }.Normalize();

        Assert.Equal(SoundMode.Everyday, settings.Mode);
        Assert.Equal(SoundMode.Everyday, settings.Profiles[0].Mode);
    }

    /// <summary>What 0.11 wrote for someone who never touched anything but the devices.</summary>
    private static AppSettings FromVersion7(params AudioProfile[] profiles) => new()
    {
        SchemaVersion = 7,
        VoiceGateEnabled = true,
        StudioVoice = false,
        AutoGainEnabled = false,
        ActiveProfileId = profiles[0].Id,
        Profiles = profiles
    };

    private static AudioProfile Old(string id, string name) => new()
    {
        Id = id, Name = name, VoiceGateEnabled = true, AutoGainEnabled = false, Mode = null, StudioVoice = null
    };

    [Fact]
    public void SomeoneFromBeforeTheModes_GetsEverydayWithTheGateOff()
    {
        var settings = FromVersion7(Old("mine", "Mine")).Normalize();

        Assert.Equal(SoundMode.Everyday, settings.Mode);
        Assert.True(settings.StudioVoice);
        Assert.False(settings.VoiceGateEnabled);
        var profile = Assert.Single(settings.Profiles);
        Assert.Equal(SoundMode.Everyday, profile.Mode);
        Assert.True(profile.StudioVoice);
        Assert.False(profile.VoiceGateEnabled);
    }

    [Theory]
    [InlineData("gaming")]
    [InlineData("preset-gaming")]
    public void TheOldGamingProfile_BecomesGame(string id)
    {
        var settings = FromVersion7(Old("mine", "Mine"), Old(id, "Gaming") with { InputGain = 1.5f }).Normalize();

        Assert.Equal(SoundMode.Game, settings.Profiles.Single(profile => profile.Id == id).Mode);
        Assert.Equal(SoundMode.Everyday, settings.Mode);
    }

    [Fact]
    public void WhoeverHadGamingOn_StartsOnGame() =>
        Assert.Equal(SoundMode.Game, FromVersion7(Old("gaming", "Gaming")).Normalize().Mode);

    [Fact]
    public void TheOldMeetingProfile_DoesNotTurnTheNewMeetingModeOn()
    {
        // That one needs a sample of your voice and a download first.
        var settings = FromVersion7(Old("meeting", "Meeting")).Normalize();

        Assert.Equal(SoundMode.Everyday, settings.Mode);
        Assert.Equal(SoundMode.Everyday, settings.Profiles[0].Mode);
    }

    [Fact]
    public void AutomaticLoudnessComesOn_UnlessSomeoneSetTheLevelsThemselves()
    {
        var settings = FromVersion7(
            Old("a", "Untouched"),
            Old("b", "Boosted") with { InputGain = 1.6f },
            Old("c", "Louder") with { OutputGain = 1.2f }).Normalize();

        Assert.Equal([true, false, false], settings.Profiles.Select(profile => profile.AutoGainEnabled));
        Assert.True(settings.AutoGainEnabled);
        Assert.False((FromVersion7(Old("a", "A")) with { InputGain = 1.6f }).Normalize().AutoGainEnabled);
    }

    [Fact]
    public void AModeThatWasChosenStaysChosen()
    {
        // The migration happens once, not on every start.
        var settings = new AppSettings
        {
            Mode = SoundMode.Game,
            StudioVoice = false,
            VoiceGateEnabled = true,
            AutoGainEnabled = false,
            Profiles = [new AudioProfile { Id = "a", Name = "A", Mode = SoundMode.Meeting, StudioVoice = false, VoiceGateEnabled = true, AutoGainEnabled = false }]
        }.Normalize();

        Assert.Equal(SoundMode.Game, settings.Mode);
        Assert.False(settings.StudioVoice);
        Assert.True(settings.VoiceGateEnabled);
        Assert.False(settings.AutoGainEnabled);
        Assert.Equal(SoundMode.Meeting, settings.Profiles[0].Mode);
        Assert.False(settings.Profiles[0].StudioVoice);
        Assert.True(settings.Profiles[0].VoiceGateEnabled);
        Assert.False(settings.Profiles[0].AutoGainEnabled);
    }

    [Fact]
    public void OldStarterProfilesNobodyUsed_GoAway()
    {
        // Balanced, Meeting and Gaming came with every install and now share their names
        // with the modes. What somebody changed, uses or points a program at stays.
        AudioProfile balanced = Old("balanced", "Balanced"),
            meeting = Old("meeting", "Meeting") with { VoiceThreshold = 0.42f, VoiceHoldMilliseconds = 400, HighPassEnabled = true, AutoGainEnabled = true },
            gaming = Old("gaming", "Gaming") with { VoiceThreshold = 0.68f, VoiceHoldMilliseconds = 160, HighPassEnabled = true };

        Assert.Equal(["Balanced"], FromVersion7(balanced, meeting, gaming).Normalize().Profiles.Select(profile => profile.Name));
        Assert.Equal(["Gaming"], FromVersion7(gaming, balanced, meeting).Normalize().Profiles.Select(profile => profile.Name));
        Assert.Equal(
            ["Balanced", "Meeting"],
            FromVersion7(balanced, meeting with { WetMix = 0.8f }, gaming).Normalize().Profiles.Select(profile => profile.Name));

        var ruled = FromVersion7(balanced, meeting, gaming) with
        {
            AutoProfileRules = [new AutoProfileRule { ProcessName = "cs2", ProfileId = "gaming" }]
        };
        Assert.Equal(["Balanced", "Gaming"], ruled.Normalize().Profiles.Select(profile => profile.Name));
        Assert.Single(ruled.Normalize().AutoProfileRules);
    }

    [Fact]
    public void AnImportedProfileWithoutAModeLeavesTheModeAlone()
    {
        var file = "{\"Version\":1,\"Profiles\":[{\"Name\":\"From 0.11\",\"InputGain\":1.5}]}";

        var profile = Assert.Single(ProfileExchange.Import(file));

        Assert.Null(profile.Mode);
        Assert.Null(profile.StudioVoice);
    }

    [Fact]
    public void AnExportedProfileTakesItsModeAlong()
    {
        var file = ProfileExchange.Export([new AudioProfile { Name = "Mine", Mode = SoundMode.Game, StudioVoice = true }]);

        Assert.Equal(SoundMode.Game, Assert.Single(ProfileExchange.Import(file)).Mode);
    }
}
