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

    private static SecondVoiceSwitch WithSomeoneElse()
    {
        var it = new SecondVoiceSwitch();
        it.Observe(0.1f, true, 0f);
        it.Observe(0.1f, true, 0f);
        Assert.True(it.IsAudible);
        return it;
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
        var it = WithSomeoneElse();
        Frames(it, 2_990, 0.7f);
        Assert.True(it.IsAudible);
        Frames(it, 20, 0.7f);
        Assert.False(it.IsRunning);
    }

    [Fact]
    public void OneOddMomentIsNotAnotherVoice()
    {
        // Alone in an echoing room with a loud fan you score below the limit now and then,
        // but seldom twice in a row.
        var it = new SecondVoiceSwitch();
        foreach (var similarity in new[] { 0.36f, 0.13f, 0.28f, 0.19f, 0.32f, float.NaN, 0.21f, 0.35f })
        {
            it.Observe(similarity, true, 0f);
            Assert.False(it.IsRunning);
        }
    }

    [Fact]
    public void AnOldAnswerDoesNotKeepItOn()
    {
        var it = WithSomeoneElse();
        for (var frame = 0; frame < 3_100; frame++)
        {
            it.Observe(0.2f, fresh: false, 0f);
        }

        Assert.False(it.IsRunning);
    }

    [Fact]
    public void AnEchoingRoomDoesNotMakeYouSomeoneElse()
    {
        // Your own voice measured in rooms with an echo and a fan scores 0.31 to 0.62.
        var it = new SecondVoiceSwitch();
        Frames(it, 2_000, 0.3f);
        Assert.False(it.IsRunning);
    }

    [Fact]
    public void StopsWhenItTakesAwayYourOwnVoiceUntilTheOtherOneIsBack()
    {
        var it = WithSomeoneElse();
        it.Observe(0.4f, true, 14f);
        Assert.False(it.IsAudible);
        Frames(it, 1_500, 0.4f);
        Assert.False(it.IsRunning);
        it.Observe(0.1f, true, 0f);
        it.Observe(0.1f, true, 0f);
        Assert.True(it.IsAudible);
    }

    [Fact]
    public void AfterTakingYourVoiceItWaitsBeforeItTriesAgain()
    {
        var it = WithSomeoneElse();
        it.Observe(0.4f, true, 14f);
        Frames(it, 790, 0.1f);
        Assert.False(it.IsAudible);
        Frames(it, 20, 0.1f);
        Assert.True(it.IsAudible);
    }

    [Fact]
    public void RemovingALotIsFineWhileSomeoneElseTalks()
    {
        var it = WithSomeoneElse();
        Frames(it, 500, 0.1f, 40f);
        Assert.True(it.IsAudible);
    }

    [Fact]
    public void ResetForgetsTheOtherVoice()
    {
        var it = WithSomeoneElse();
        it.Reset();
        Assert.False(it.IsRunning);
    }
}
