using System.IO;
using Muted.App.Services;
using NAudio.Wave;

namespace Muted.Audio.Windows.Tests;

public sealed class LocalAudioPlayerTests
{
    [Fact]
    public void DiagnosisWavHasCorrectFormatDurationAndSamples()
    {
        var samples = Enumerable.Range(0, 48_000).Select(i => .5f * MathF.Sin(i * .1f)).ToArray();
        using var reader = new WaveFileReader(new MemoryStream(LocalAudioPlayer.WaveBytes(samples)));
        Assert.Equal(48_000, reader.WaveFormat.SampleRate);
        Assert.Equal(16, reader.WaveFormat.BitsPerSample);
        Assert.Equal(1, reader.WaveFormat.Channels);
        Assert.Equal(TimeSpan.FromSeconds(1), reader.TotalTime);
        var decoded = reader.ToSampleProvider();
        var actual = new float[samples.Length];
        Assert.Equal(samples.Length, decoded.Read(actual, 0, actual.Length));
        Assert.All(samples.Zip(actual), pair => Assert.InRange(Math.Abs(pair.First - pair.Second), 0, .0001f));
    }
}
