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

    private static AudioDeviceInfo Output(string name, bool isHeadphones = false) =>
        new("id", name, AudioDeviceKind.Output, IsHeadphones: isHeadphones);
}
