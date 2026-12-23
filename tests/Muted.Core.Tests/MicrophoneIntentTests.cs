using Muted.Core.Audio;

namespace Muted.Core.Tests;

/// <summary>What the user asked for has to outlive everything the audio does by itself.</summary>
public sealed class MicrophoneIntentTests
{
    [Fact]
    public void Start_WithStartMutedOpensMuted()
    {
        var intent = new MicrophoneIntent();

        intent.Start(startMuted: true);

        Assert.True(intent.WantsRunning);
        Assert.True(intent.IsMuted);
    }

    [Fact]
    public void Start_NeverUnmutes()
    {
        var intent = new MicrophoneIntent { IsMuted = true };

        intent.Start(startMuted: false);

        Assert.True(intent.IsMuted);
    }

    [Fact]
    public void Stop_StaysMutedWhileTheAudioIsStillRunning()
    {
        var intent = new MicrophoneIntent();
        intent.Start(startMuted: false);
        intent.IsMuted = true;

        intent.Stop();

        Assert.False(intent.WantsRunning);
        Assert.True(intent.IsMuted);
    }

    [Fact]
    public void Returned_NamesTheMicrophoneThatIsOpen()
    {
        Assert.Equal(
            "Headset (Arctis 7) is back. Muted is cleaning it again.",
            MicrophoneNotice.Returned("Headset (Arctis 7)", isStandIn: false, isMuted: false));
    }

    [Fact]
    public void Returned_SaysThatAnotherMicrophoneStandsIn()
    {
        Assert.Equal(
            "Your own microphone is still gone, so Muted now uses Webcam (C920).",
            MicrophoneNotice.Returned("Webcam (C920)", isStandIn: true, isMuted: false));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Returned_SaysThatYouAreStillMuted(bool isStandIn)
    {
        Assert.EndsWith(" You are still muted.", MicrophoneNotice.Returned("Webcam (C920)", isStandIn, isMuted: true));
    }
}
