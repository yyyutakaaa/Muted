using Muted.Core.Audio;
using Muted.Core.Support;

namespace Muted.Core.Tests;

/// <summary>The one line under Game, Everyday and Meeting: what it is for, or what is wrong.</summary>
public sealed class ModeStatusTests
{
    private static ModeState Running(SoundMode mode) =>
        new(mode, IsRunning: true, Cleaner: StudioVoiceStatus.Active, Meeting: mode == SoundMode.Meeting ? MeetingStatus.Listening : MeetingStatus.Off);

    [Theory]
    [InlineData(SoundMode.Game, "Lighter cleaning, so your game keeps the processor.")]
    [InlineData(SoundMode.Everyday, "The best sound for one voice. Takes out noise, keyboards and room echo.")]
    [InlineData(SoundMode.Meeting, "Also takes out one other person in the room. Too heavy next to a game.")]
    public void EachModeSaysWhatItIsFor(SoundMode mode, string text)
    {
        Assert.Equal(text, ModeStatus.Hint(new ModeState(mode)));
        Assert.Equal(text, ModeStatus.Hint(Running(mode)));
        Assert.False(ModeStatus.IsProblem(Running(mode)));
    }

    [Fact]
    public void ABusyPcIsSaidInPlainWords()
    {
        foreach (var state in new[] { Running(SoundMode.Everyday) with { SteppedDown = true }, Running(SoundMode.Game) with { Cleaner = StudioVoiceStatus.Resting } })
        {
            Assert.Equal("Your PC is busy, so something lighter cleans for now. It switches back by itself.", ModeStatus.Hint(state));
            Assert.False(ModeStatus.IsProblem(state));
        }
    }

    [Fact]
    public void ACleanerThatCannotRunIsAProblem()
    {
        var state = Running(SoundMode.Everyday) with { Cleaner = StudioVoiceStatus.Unavailable };

        Assert.Equal("This cleaner could not start on your PC, so the standard noise removal does the work.", ModeStatus.Hint(state));
        Assert.True(ModeStatus.IsProblem(state));
    }

    [Theory]
    [InlineData(MeetingStatus.Removing, "Taking out someone else's voice.", false)]
    [InlineData(MeetingStatus.Loading, "Loading. Everyday does the cleaning until Meeting is ready.", false)]
    [InlineData(MeetingStatus.TooSlow, "Your PC cannot keep up with Meeting, so Everyday does the cleaning.", true)]
    [InlineData(MeetingStatus.Unavailable, "Meeting could not start on your PC, so Everyday does the cleaning.", true)]
    public void MeetingSaysWhereItStands(MeetingStatus status, string text, bool problem)
    {
        var state = Running(SoundMode.Meeting) with { Meeting = status };

        Assert.Equal(text, ModeStatus.Hint(state));
        Assert.Equal(problem, ModeStatus.IsProblem(state));
    }

    [Fact]
    public void SwitchedOffInExpert_TheModesMakeNoDifference() =>
        Assert.Equal(
            "The AI cleaner is switched off in Expert, so these three sound the same.",
            ModeStatus.Hint(Running(SoundMode.Everyday) with { AiCleaner = false }));

    [Fact]
    public void NothingIsClaimedWhileNoiseRemovalIsOff() =>
        Assert.Equal(
            "Lighter cleaning, so your game keeps the processor.",
            ModeStatus.Hint(Running(SoundMode.Game) with { RemovesNoise = false, Cleaner = StudioVoiceStatus.Loading }));
}
