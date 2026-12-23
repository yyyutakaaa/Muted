using Muted.Core.Speech;

namespace Muted.Core.Tests;

public sealed class SecondVoiceSwitchTests
{
    private static void Frames(SecondVoiceSwitch it, int count, float similarity, float removedDb = 0f)
    {
        for (var frame = 0; frame < count; frame++)
        {
            it.Observe(similarity, fresh: frame % 40 == 0, removedDb);
        }
    }

    [Fact]
    public void StaysOffWhileOnlyYouTalk()
    {
        var it = new SecondVoiceSwitch();
        Frames(it, 6_000, 0.7f);
        Frames(it, 1_000, float.NaN);
        Assert.False(it.IsRunning);
        Assert.False(it.IsAudible);
    }

    [Fact]
    public void AnotherVoiceTurnsItOnForHalfAMinute()
    {
        var it = new SecondVoiceSwitch();
        it.Observe(0.2f, true, 0f);
        Assert.True(it.IsRunning && it.IsAudible);
        Frames(it, 2_990, 0.7f);
        Assert.True(it.IsAudible);
        Frames(it, 20, 0.7f);
        Assert.False(it.IsRunning);
    }

    [Fact]
    public void AnOldAnswerDoesNotKeepItOn()
    {
        var it = new SecondVoiceSwitch();
        it.Observe(0.2f, true, 0f);
        for (var frame = 0; frame < 3_100; frame++)
        {
            it.Observe(0.2f, fresh: false, 0f);
        }

        Assert.False(it.IsRunning);
    }

    [Fact]
    public void StepsBackWhenItTakesAwayYourOwnVoice()
    {
        var it = new SecondVoiceSwitch();
        it.Observe(0.2f, true, 0f);
        it.Observe(0.6f, true, 14f);
        Assert.True(it.IsRunning);
        Assert.False(it.IsAudible);
        Frames(it, 790, 0.6f);
        Assert.False(it.IsAudible);
        Frames(it, 20, 0.6f);
        Assert.True(it.IsAudible);
    }

    [Fact]
    public void RemovingALotIsFineWhileSomeoneElseTalks()
    {
        var it = new SecondVoiceSwitch();
        it.Observe(0.2f, true, 0f);
        Frames(it, 500, 0.1f, 40f);
        Assert.True(it.IsAudible);
    }

    [Fact]
    public void ResetForgetsTheOtherVoice()
    {
        var it = new SecondVoiceSwitch();
        it.Observe(0.2f, true, 0f);
        it.Reset();
        Assert.False(it.IsRunning);
    }
}
