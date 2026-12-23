using Muted.Core.Audio;

namespace Muted.Core.Tests;

/// <summary>One slider for the warm voice, and the five amounts behind it.</summary>
public sealed class WarmVoiceTests
{
    [Fact]
    public void AllTheWayDownIsOff() => Assert.False(WarmVoice.At(0f).Enabled);

    [Fact]
    public void AllTheWayUpIsTheOldRadioPreset() =>
        Assert.Equal(new VoiceCharacterOptions(true, 0.75f, 0.7f, 0.7f, 0.6f, 0.35f), WarmVoice.At(1f));

    [Theory]
    [InlineData(0.25f)]
    [InlineData(0.6f)]
    [InlineData(1f)]
    public void TheSliderComesBackWhereItWas(float amount) =>
        Assert.Equal(amount, WarmVoice.AmountOf(WarmVoice.At(amount)), 0.001f);

    [Fact]
    public void AVoiceSomeoneMixedThemselvesStillHasAPlaceOnTheSlider()
    {
        Assert.Equal(0f, WarmVoice.AmountOf(new VoiceCharacterOptions(false)));
        Assert.InRange(WarmVoice.AmountOf(new VoiceCharacterOptions(true, 1f, 1f, 1f, 1f, 1f)), 0.99f, 1f);
        Assert.InRange(WarmVoice.AmountOf(new VoiceCharacterOptions(true, 0.6f, 0.5f, 0.6f, 0.5f, 0.3f)), 0.7f, 0.95f);
    }

    [Fact]
    public void NonsenseIsIgnored()
    {
        Assert.False(WarmVoice.At(float.NaN).Enabled);
        Assert.Equal(WarmVoice.At(1f), WarmVoice.At(7f));
    }
}
