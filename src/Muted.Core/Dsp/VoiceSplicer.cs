namespace Muted.Core.Dsp;

/// <summary>
/// Meeting's voice isolation works at 16 kHz, so it knows nothing above 8 kHz. This puts
/// its voice back into the full 48 kHz sound: below 7.4 kHz you hear the isolation itself,
/// above that the sound it started from, turned down as far as the isolation turned down
/// the band just below. That sounds clearly better than using the isolation as a mask.
/// Allocates nothing per call.
/// </summary>
public sealed class VoiceSplicer
{
    public const int FrameSize = 480;

    /// <summary>How many 48 kHz samples the filters look back and ahead.</summary>
    public const int Reach = 96;

    /// <summary>How many 16 kHz samples one frame needs.</summary>
    public const int VoiceSamples = ((FrameSize + (2 * Reach)) / 3) + 1;

    private const int Taps = (2 * Reach) + 1;
    private const double SampleRate = 48_000;

    // Below this the highs follow: 25 dB is where the isolation's own leftovers are.
    private const float Floor = 0.0562f;

    private const float PowerSmoothing = 0.6f;
    private const float ClosingSpeed = 0.35f;

    private static readonly float[] Low = LowPass(7_400);
    private static readonly float[] Band = Low.Zip(LowPass(4_000), (upper, lower) => upper - lower).ToArray();

    // The 16 kHz samples fall on every third 48 kHz sample; one set of taps per position.
    private static readonly float[][] UpsampleLow = Enumerable.Range(0, 3).Select(phase => EveryThird(Low, phase)).ToArray();
    private static readonly float[][] UpsampleBand = Enumerable.Range(0, 3).Select(phase => EveryThird(Band, phase)).ToArray();

    private float _voicePower;
    private float _topPower;
    private float _gain = 1f;

    public void Reset()
    {
        _voicePower = 0f;
        _topPower = 0f;
        _gain = 1f;
    }

    /// <param name="top">The full sound: the frame with <see cref="Reach"/> samples before and after it.</param>
    /// <param name="voice"><see cref="VoiceSamples"/> isolated samples at 16 kHz.</param>
    /// <param name="firstVoiceSample">Where in <paramref name="top"/> the first of those belongs, 0 to 2.</param>
    /// <param name="output">Receives one frame.</param>
    public void Process(ReadOnlySpan<float> top, ReadOnlySpan<float> voice, int firstVoiceSample, Span<float> output)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(top.Length, FrameSize + (2 * Reach));
        ArgumentOutOfRangeException.ThrowIfNotEqual(voice.Length, VoiceSamples);
        ArgumentOutOfRangeException.ThrowIfNotEqual(output.Length, FrameSize);
        ArgumentOutOfRangeException.ThrowIfNegative(firstVoiceSample);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(firstVoiceSample, 2);

        // How much the isolation turned 4 to 7.4 kHz down, measured on every fourth sample.
        float voicePower = 1e-10f, topPower = 1e-10f;
        for (var index = 0; index < FrameSize; index += 4)
        {
            var isolated = Upsample(voice, index - firstVoiceSample, UpsampleBand);
            var full = Dot(top.Slice(index, Taps), Band);
            voicePower += isolated * isolated;
            topPower += full * full;
        }

        _voicePower += (voicePower - _voicePower) * PowerSmoothing;
        _topPower += (topPower - _topPower) * PowerSmoothing;
        var target = Math.Clamp(MathF.Sqrt(_voicePower / _topPower), Floor, 1f);
        var previous = _gain;

        // Opens at once, so the start of a word keeps its edge; closes over a few frames.
        _gain = target >= previous ? target : previous + ((target - previous) * ClosingSpeed);
        for (var index = 0; index < FrameSize; index++)
        {
            var gain = previous + ((_gain - previous) * Math.Min(1f, (index + 1) / 120f));
            var highs = top[index + Reach] - Dot(top.Slice(index, Taps), Low);
            output[index] = Upsample(voice, index - firstVoiceSample, UpsampleLow) + (highs * gain);
        }
    }

    /// <summary>The isolated voice at one 48 kHz position, counted from its first sample.</summary>
    private static float Upsample(ReadOnlySpan<float> voice, int start, float[][] phases)
    {
        // The filter covers positions start to start + 192; the first sample in reach is
        // the next multiple of three.
        var first = start <= 0 ? 0 : (start + 2) / 3;
        var phase = (first * 3) - start;
        var skip = phase / 3;
        var taps = phases[phase % 3];
        var count = Math.Min(taps.Length - skip, voice.Length - first);
        return Dot(voice.Slice(first, count), taps.AsSpan(skip, count));
    }

    private static float Dot(ReadOnlySpan<float> samples, ReadOnlySpan<float> taps)
    {
        var sum = System.Numerics.Vector<float>.Zero;
        var width = System.Numerics.Vector<float>.Count;
        var index = 0;
        for (; index + width <= taps.Length; index += width)
        {
            sum += new System.Numerics.Vector<float>(samples[index..]) * new System.Numerics.Vector<float>(taps[index..]);
        }

        var total = System.Numerics.Vector.Sum(sum);
        for (; index < taps.Length; index++)
        {
            total += samples[index] * taps[index];
        }

        return total;
    }

    private static float[] EveryThird(float[] taps, int phase) =>
        Enumerable.Range(0, ((Taps - 1 - phase) / 3) + 1).Select(index => taps[phase + (index * 3)] * 3f).ToArray();

    /// <summary>A symmetric low-pass filter with a Kaiser window, 50 dB down 370 Hz above the cut-off.</summary>
    private static float[] LowPass(double cutoff)
    {
        const double beta = 4.55;
        var taps = new double[Taps];
        for (var index = 0; index < Taps; index++)
        {
            var distance = index - Reach;
            var angle = 2 * Math.PI * cutoff / SampleRate * distance;
            var sinc = distance == 0 ? 2 * cutoff / SampleRate : Math.Sin(angle) / (Math.PI * distance);
            taps[index] = sinc * Bessel(beta * Math.Sqrt(1 - Math.Pow(distance / (double)Reach, 2))) / Bessel(beta);
        }

        var sum = taps.Sum();
        return taps.Select(tap => (float)(tap / sum)).ToArray();
    }

    private static double Bessel(double x)
    {
        double sum = 1, term = 1;
        for (var index = 1; index < 30; index++)
        {
            term *= Math.Pow(x / (2 * index), 2);
            sum += term;
        }

        return sum;
    }
}
