using Muted.Core.Audio;

namespace Muted.Core.Tests;

/// <summary>A Bluetooth headset that also has to play sends its microphone in phone quality.</summary>
public sealed class MicrophoneQualityTests
{
    [Theory]
    [InlineData(8_000, "8 kHz")]
    [InlineData(16_000, "16 kHz")]
    public void PhoneQualityGetsAWarning(int rate, string shown) =>
        Assert.Contains(shown, MicrophoneQuality.Warning(new AudioDeviceFormatInfo(rate, 1, 16)));

    [Theory]
    [InlineData(32_000)]
    [InlineData(44_100)]
    [InlineData(48_000)]
    public void AnOrdinaryMicrophoneDoesNot(int rate) =>
        Assert.Null(MicrophoneQuality.Warning(new AudioDeviceFormatInfo(rate, 1, 32)));

    [Fact]
    public void AnUnknownFormatDoesNot() => Assert.Null(MicrophoneQuality.Warning(null));
}
