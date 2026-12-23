using System.Numerics;
using Muted.Core.Dsp;

namespace Muted.Audio.Windows.Tests;

/// <summary>
/// Compares cleaned speech with the clean original. Both numbers move when words get lost,
/// which is what people notice first, and hardly move between processor types.
/// </summary>
internal static class SoundScores
{
    private const int IntelligibilityRate = 10_000;
    private const int Window = 256;
    private const int Hop = 128;
    private const int FftSize = 512;
    private const int Bands = 15;
    private const int Segment = 30;

    /// <summary>
    /// ESTOI (Jensen and Taal, 2016): how well a listener would understand the speech, 0 to
    /// 1. Follows the pystoi package step by step, so its published numbers compare.
    /// </summary>
    public static double Intelligibility(float[] clean48k, float[] processed48k)
    {
        var (clean, processed) = RemoveSilence(Resample(clean48k), Resample(processed48k));
        var x = BandLevels(clean);
        var y = BandLevels(processed);
        var frames = x.GetLength(1);
        if (frames < Segment)
        {
            throw new ArgumentException("The clip holds too little speech to judge.");
        }

        var sum = 0.0;
        for (var end = Segment; end <= frames; end++)
        {
            var a = Normalized(x, end - Segment);
            var b = Normalized(y, end - Segment);
            for (var index = 0; index < a.Length; index++)
            {
                sum += a[index] * b[index];
            }
        }

        return sum / Segment / (frames - Segment + 1);
    }

    /// <summary>The percentage of speech, in pieces of 20 ms, that came out more than 10 dB too quiet.</summary>
    public static double LostSpeech(float[] clean48k, float[] processed48k)
    {
        const int piece = 960;
        var clean = Powers(clean48k, piece);
        var processed = Powers(processed48k, piece);
        var threshold = clean.Max() * 1e-3;
        var speech = Enumerable.Range(0, clean.Length).Where(index => clean[index] > threshold).ToArray();
        return 100.0 * speech.Count(index => processed[index] < clean[index] * 0.1) / speech.Length;
    }

    /// <summary>How much of the output is the original signal, in dB. High means untouched.</summary>
    public static double Faithfulness(float[] clean, float[] processed)
    {
        double cross = 0, energy = 0;
        for (var index = 0; index < clean.Length; index++)
        {
            cross += (double)clean[index] * processed[index];
            energy += (double)clean[index] * clean[index];
        }

        var gain = cross / energy;
        double target = 0, error = 0;
        for (var index = 0; index < clean.Length; index++)
        {
            target += gain * clean[index] * gain * clean[index];
            error += Math.Pow(processed[index] - (gain * clean[index]), 2);
        }

        return 10 * Math.Log10(target / Math.Max(error, 1e-12));
    }

    /// <summary>Mean level in dB, for how much noise is left when nobody talks.</summary>
    public static double LevelDb(ReadOnlySpan<float> samples)
    {
        var sum = 0.0;
        foreach (var sample in samples)
        {
            sum += (double)sample * sample;
        }

        return 10 * Math.Log10((sum / samples.Length) + 1e-12);
    }

    private static double[] Powers(float[] samples, int piece)
    {
        var powers = new double[samples.Length / piece];
        for (var index = 0; index < powers.Length; index++)
        {
            powers[index] = Math.Pow(10, LevelDb(samples.AsSpan(index * piece, piece)) / 10);
        }

        return powers;
    }

    // 48 kHz to 10 kHz: a windowed sinc below 4.75 kHz. Every fifth output sample falls on
    // an input sample again, so five sets of weights are enough.
    private const int KernelHalf = 480;
    private static readonly float[][] Kernels = Enumerable.Range(0, 5).Select(phase =>
    {
        const double cutoff = 4_750.0 / 48_000;
        return Enumerable.Range(-KernelHalf, (2 * KernelHalf) + 1).Select(tap =>
        {
            var distance = tap - (phase * 4.8 % 1);
            var angle = 2 * Math.PI * cutoff * distance;
            var sinc = Math.Abs(distance) < 1e-9 ? 1 : Math.Sin(angle) / angle;
            return Math.Abs(distance) > KernelHalf ? 0f
                : (float)(2 * cutoff * sinc * (0.5 + (0.5 * Math.Cos(Math.PI * distance / KernelHalf))));
        }).ToArray();
    }).ToArray();

    private static double[] Resample(float[] samples)
    {
        var padded = new float[samples.Length + (2 * KernelHalf) + 1];
        samples.CopyTo(padded.AsSpan(KernelHalf));
        var output = new double[samples.Length * 5 / 24];
        for (var index = 0; index < output.Length; index++)
        {
            output[index] = Dot(padded.AsSpan(index * 24 / 5, (2 * KernelHalf) + 1), Kernels[index % 5]);
        }

        return output;
    }

    private static double Dot(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        var sum = Vector<float>.Zero;
        var index = 0;
        for (; index + Vector<float>.Count <= a.Length; index += Vector<float>.Count)
        {
            sum += new Vector<float>(a[index..]) * new Vector<float>(b[index..]);
        }

        var total = (double)Vector.Sum(sum);
        for (; index < a.Length; index++)
        {
            total += a[index] * b[index];
        }

        return total;
    }

    private static double[] Hann(int size) =>
        Enumerable.Range(1, size).Select(index => 0.5 - (0.5 * Math.Cos(2 * Math.PI * index / (size + 1)))).ToArray();

    /// <summary>Drops the frames in which the clean speech is over 40 dB below its loudest.</summary>
    private static (double[] Clean, double[] Processed) RemoveSilence(double[] clean, double[] processed)
    {
        var window = Hann(Window);
        var starts = Enumerable.Range(0, (clean.Length - Window + Hop - 1) / Hop).Select(index => index * Hop).ToArray();
        var energy = starts.Select(start =>
        {
            var sum = 0.0;
            for (var index = 0; index < Window; index++)
            {
                var value = clean[start + index] * window[index];
                sum += value * value;
            }

            return 10 * Math.Log10(sum + 1e-30);
        }).ToArray();
        var loudest = energy.Max();
        var kept = starts.Where((_, index) => energy[index] > loudest - 40).ToArray();
        var length = ((kept.Length - 1) * Hop) + Window;
        var (x, y) = (new double[length], new double[length]);
        for (var frame = 0; frame < kept.Length; frame++)
        {
            for (var index = 0; index < Window; index++)
            {
                x[(frame * Hop) + index] += clean[kept[frame] + index] * window[index];
                y[(frame * Hop) + index] += processed[kept[frame] + index] * window[index];
            }
        }

        return (x, y);
    }

    /// <summary>Levels in fifteen third-octave bands from 150 Hz, per frame.</summary>
    private static double[,] BandLevels(double[] samples)
    {
        var window = Hann(Window);
        var fft = new Fft(FftSize);
        var frames = (samples.Length - Window + Hop - 1) / Hop;
        var levels = new double[Bands, frames];
        var edges = Enumerable.Range(0, Bands).Select(band => (
            Low: NearestBin(150 * Math.Pow(2, ((2 * band) - 1) / 6.0)),
            High: NearestBin(150 * Math.Pow(2, ((2 * band) + 1) / 6.0)))).ToArray();
        for (var frame = 0; frame < frames; frame++)
        {
            var real = new float[FftSize];
            var imaginary = new float[FftSize];
            for (var index = 0; index < Window; index++)
            {
                real[index] = (float)(samples[(frame * Hop) + index] * window[index]);
            }

            fft.Forward(real, imaginary);
            for (var band = 0; band < Bands; band++)
            {
                var sum = 0.0;
                for (var bin = edges[band].Low; bin < edges[band].High; bin++)
                {
                    sum += ((double)real[bin] * real[bin]) + ((double)imaginary[bin] * imaginary[bin]);
                }

                levels[band, frame] = Math.Sqrt(sum);
            }
        }

        return levels;
    }

    private static int NearestBin(double frequency) =>
        (int)Math.Round(frequency * FftSize / IntelligibilityRate);

    /// <summary>One segment with every band, and then every frame, brought to zero mean and unit length.</summary>
    private static double[] Normalized(double[,] levels, int start)
    {
        var segment = new double[Bands * Segment];
        for (var band = 0; band < Bands; band++)
        {
            for (var frame = 0; frame < Segment; frame++)
            {
                segment[(band * Segment) + frame] = levels[band, start + frame];
            }
        }

        for (var band = 0; band < Bands; band++)
        {
            Normalize(segment, band * Segment, 1, Segment);
        }

        for (var frame = 0; frame < Segment; frame++)
        {
            Normalize(segment, frame, Segment, Bands);
        }

        return segment;
    }

    private static void Normalize(double[] values, int start, int step, int count)
    {
        double mean = 0, energy = 0;
        for (var index = 0; index < count; index++)
        {
            mean += values[start + (index * step)] / count;
        }

        for (var index = 0; index < count; index++)
        {
            ref var value = ref values[start + (index * step)];
            value -= mean;
            energy += value * value;
        }

        var scale = energy > 1e-20 ? 1 / Math.Sqrt(energy) : 0;
        for (var index = 0; index < count; index++)
        {
            values[start + (index * step)] *= scale;
        }
    }
}
