using Muted.Core.Audio;

namespace Muted.Core.Tests;

public sealed class SpeakerEchoTests
{
    [Theory]
    [InlineData("Headphones (Realtek(R) Audio)", true)]
    [InlineData("Hoofdtelefoon (Realtek(R) Audio)", true)]
    [InlineData("Koptelefoon (WH-1000XM4 Stereo)", true)]
    [InlineData("Speakers (HyperX Cloud II Wireless Headset)", true)]
    [InlineData("Headset Earphone (Jabra Evolve2 65)", true)]
    [InlineData("AirPods Pro", true)]
    [InlineData("Speakers (Realtek(R) Audio)", false)]
    [InlineData("Luidsprekers (Realtek(R) Audio)", false)]
    [InlineData("DELL U2723QE (NVIDIA High Definition Audio)", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void KnowsHeadphonesByTheirName(string? name, bool expected)
    {
        Assert.Equal(expected, SpeakerEcho.SoundsLikeHeadphones(name));
    }

    [Fact]
    public void OnlySpeakersNeedEchoCancellation()
    {
        Assert.True(SpeakerEcho.IsNeeded(Output("Speakers (Realtek(R) Audio)")));
        Assert.False(SpeakerEcho.IsNeeded(null));

        // Windows knows many headphones by the kind of socket, whatever they are called.
        Assert.False(SpeakerEcho.IsNeeded(Output("Realtek(R) Audio", isHeadphones: true)));
    }

    [Fact]
    public void TheEchoSwitchSaysWhetherYouNeedIt()
    {
        var speakers = Output("Speakers (Realtek(R) Audio)");
        var headphones = Output("Headphones (USB)", isHeadphones: true);

        Assert.Equal("Turn this on when you hear others through speakers, so they do not hear themselves.", SpeakerEcho.Hint(speakers, enabled: false));
        Assert.Equal("Takes the sound of Speakers (Realtek(R) Audio) out of your microphone.", SpeakerEcho.Hint(speakers, enabled: true));
        Assert.Equal("Not needed: you listen on headphones, and your microphone does not hear those.", SpeakerEcho.Hint(headphones, enabled: false));
        Assert.Equal("Not needed: you listen on headphones, and your microphone does not hear those.", SpeakerEcho.Hint(headphones, enabled: true));
        Assert.Equal("There are no speakers to listen to.", SpeakerEcho.Hint(null, enabled: true));
    }

    private static AudioDeviceInfo Output(string name, bool isHeadphones = false) =>
        new("id", name, AudioDeviceKind.Output, IsHeadphones: isHeadphones);
}
