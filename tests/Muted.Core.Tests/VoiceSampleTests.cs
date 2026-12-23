using Muted.Core.Speech;

namespace Muted.Core.Tests;

public sealed class VoiceSampleTests
{
    private static float[] Recording()
    {
        // Ten seconds at 48 kHz: near silence, with three loud seconds from second 5.
        var random = new Random(3);
        return Enumerable.Range(0, 480_000)
            .Select(index => (index is >= 240_000 and < 384_000 ? 0.3f : 0.001f) * ((random.NextSingle() * 2f) - 1f) * MathF.Sin(index * 0.05f))
            .ToArray();
    }

    [Fact]
    public void TakesTheLoudestThreeSecondsAtAFixedLevel()
    {
        var sample = VoiceSample.FromRecording(Recording());
        Assert.NotNull(sample);
        Assert.Equal(48_000, sample.Samples.Length);
        var power = sample.Samples.ToArray().Average(value => value * value);
        Assert.Equal(-26, 10 * Math.Log10(power), 0.2);
        Assert.True(sample.Samples[..800].ToArray().Average(MathF.Abs) > 0.005);
    }

    [Fact]
    public void RefusesARecordingThatIsTooShortOrEmpty()
    {
        Assert.Null(VoiceSample.FromRecording(new float[100_000]));
        Assert.Null(VoiceSample.FromRecording(new float[300_000]));
    }

    [Fact]
    public void SurvivesBeingSaved()
    {
        var sample = VoiceSample.FromRecording(Recording())!;
        using var file = new MemoryStream();
        sample.Save(file);
        Assert.Equal(44 + 96_000, file.Length);
        file.Position = 0;
        var back = VoiceSample.Load(file);
        Assert.NotNull(back);
        Assert.Equal(sample.Samples.Length, back.Samples.Length);
        Assert.Equal(sample.Samples[1234], back.Samples[1234], 0.0001f);
    }

    [Fact]
    public void ADamagedFileIsNoSample()
    {
        Assert.Null(VoiceSample.Load(new MemoryStream([1, 2, 3])));
        Assert.Null(VoiceSample.Load(new MemoryStream(new byte[96_044])));
    }
}
