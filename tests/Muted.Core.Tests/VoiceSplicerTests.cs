using Muted.Core.Dsp;

namespace Muted.Core.Tests;

public sealed class VoiceSplicerTests
{
    private const int Frame = VoiceSplicer.FrameSize;
    private const int Reach = VoiceSplicer.Reach;

    private static float Tone(double frequency, int index, double rate) => (float)(0.2 * Math.Sin(2 * Math.PI * frequency * index / rate));

    /// <summary>Runs both bands of a signal through the splicer, frame by frame.</summary>
    private static float[] Run(Func<int, float> full, Func<double, float> low, int frames)
    {
        var splicer = new VoiceSplicer();
        var output = new float[frames * Frame];
        var top = new float[Frame + (2 * Reach)];
        var voice = new float[VoiceSplicer.VoiceSamples];
        for (var frame = 0; frame < frames; frame++)
        {
            for (var index = 0; index < top.Length; index++)
            {
                top[index] = full((frame * Frame) - Reach + index);
            }

            for (var index = 0; index < voice.Length; index++)
            {
                voice[index] = low((frame * Frame) - Reach + (index * 3));
            }

            splicer.Process(top, voice, firstVoiceSample: 0, output.AsSpan(frame * Frame, Frame));
        }

        return output;
    }

    private static double Level(ReadOnlySpan<float> samples)
    {
        var sum = 0.0;
        foreach (var sample in samples)
        {
            sum += sample * sample;
        }

        return 10 * Math.Log10((sum / samples.Length) + 1e-12);
    }

    [Fact]
    public void TheSameVoiceInBothBandsComesOutUnchanged()
    {
        float Signal(double at) => (float)(0.2 * Math.Sin(2 * Math.PI * 440 * at / 48_000)) + (float)(0.05 * Math.Sin(2 * Math.PI * 5_000 * at / 48_000));
        var output = Run(index => Signal(index) + Tone(12_000, index, 48_000), Signal, 40);
        for (var index = 10 * Frame; index < output.Length; index++)
        {
            Assert.Equal(Signal(index) + Tone(12_000, index, 48_000), output[index], 0.004);
        }
    }

    [Fact]
    public void WhatTheIsolationRemovedStaysGoneInTheHighsToo()
    {
        var output = Run(
            index => Tone(5_500, index, 48_000) + Tone(12_000, index, 48_000),
            _ => 0f,
            40);
        Assert.InRange(Level(output.AsSpan(30 * Frame)), -60, -40);
    }

    [Fact]
    public void TheHighsComeBackWithinAFrameWhenYouStart()
    {
        // The voice starts at frame 20.
        float Voice(double at) => at < 20 * Frame ? 0f : (float)(0.2 * Math.Sin(2 * Math.PI * 5_500 * at / 48_000));
        var output = Run(index => Tone(5_500, index, 48_000) + Tone(12_000, index, 48_000), Voice, 40);
        Assert.True(Level(output.AsSpan(18 * Frame, Frame)) < -35);
        Assert.True(Level(output.AsSpan(21 * Frame, Frame)) > -16);
    }
}
