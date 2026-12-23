using Muted.Core.Speech;

namespace Muted.Core.Tests;

/// <summary>Recording your voice for Meeting: it stops when it heard enough, not after a fixed time.</summary>
public sealed class VoiceSampleTakeTests
{
    [Fact]
    public void ItIsDoneOnceYouTalkedLongEnough()
    {
        Assert.False(VoiceSampleTake.IsDone(recordedFrames: 800, speechFrames: 500));
        Assert.True(VoiceSampleTake.IsDone(recordedFrames: 900, speechFrames: 800));
    }

    [Fact]
    public void ItDoesNotWaitForeverForSomeoneWhoSaysNothing() =>
        Assert.True(VoiceSampleTake.IsDone(VoiceSampleTake.MaximumSeconds * 100, speechFrames: 0));

    [Fact]
    public void TheBarFollowsYourVoiceAndNotTheClock()
    {
        Assert.Equal(0, VoiceSampleTake.Progress(speechFrames: 0));
        Assert.Equal(0.5, VoiceSampleTake.Progress(speechFrames: 400), 3);
        Assert.Equal(1, VoiceSampleTake.Progress(speechFrames: 2_000));
    }

    [Fact]
    public void TheTextLastsLongerThanItNeeds()
    {
        // At a quick 180 words a minute it still has to fill eight seconds.
        Assert.True(VoiceSampleTake.ReadingText.Split(' ').Length / 3.0 > 8);
        Assert.True(VoiceSampleTake.IsSpeech(0.8f));
        Assert.False(VoiceSampleTake.IsSpeech(0.3f));
    }
}
