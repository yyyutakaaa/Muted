using System.IO;
using Muted.Audio.Windows.Dsp;
using Muted.Core.Audio;

namespace Muted.Audio.Windows.Tests;

public sealed class DpdfNetProcessorTests
{
    private const int Frame = 480;

    /// <summary>Ceva's own runtime for both models, and ONNX Runtime for processors without AVX2.</summary>
    public static TheoryData<string> Models => new() { "fast dpdfnet2", "fast dpdfnet8", "onnx dpdfnet2" };

    private static string ModelFile(string name) => Path.Combine(AppContext.BaseDirectory, "models", name);

    private static DpdfNetProcessor Create(string name) => name switch
    {
        "fast dpdfnet2" => new DpdfNetProcessor(new DpdfNetNative(StudioModel.DpdfNet2, ModelFile("dpdfnet2_48khz_hr.f32")), name),
        "fast dpdfnet8" => new DpdfNetProcessor(new DpdfNetNative(StudioModel.DpdfNet8, ModelFile("dpdfnet8_48khz_hr.f32")), name),
        _ => new DpdfNetProcessor(new DpdfNetOnnx(ModelFile("dpdfnet2_48khz_hr.onnx")), name)
    };

    private static float[] Clean(DpdfNetProcessor processor, float[] signal)
    {
        var output = new float[signal.Length];
        for (var start = 0; start + Frame <= signal.Length; start += Frame)
        {
            processor.Process(signal.AsSpan(start, Frame), output.AsSpan(start, Frame));
        }

        return output;
    }

    /// <summary>The two runtimes round differently, so they agree closely instead of exactly.</summary>
    [Fact]
    public void TheFastRuntimeSoundsTheSameAsOnnxRuntime()
    {
        var signal = QualityHarnessTests.NoisyRecording();
        using var fast = Create("fast dpdfnet2");
        using var onnx = Create("onnx dpdfnet2");
        var expected = Clean(onnx, signal);
        var actual = Clean(fast, signal);

        double energy = 0, error = 0;
        for (var index = 0; index < expected.Length; index++)
        {
            energy += expected[index] * (double)expected[index];
            error += (expected[index] - (double)actual[index]) * (expected[index] - (double)actual[index]);
        }

        var difference = 10 * Math.Log10(energy / error);
        Assert.True(difference > 25, $"The difference is only {difference:0.0} dB below the voice.");
    }

    [Fact]
    public void ProcessingAFrameAllocatesNothing()
    {
        using var processor = Create("fast dpdfnet8");
        var input = SpeechFixture.Load().AsSpan(0, Frame).ToArray();
        var output = new float[Frame];
        for (var frame = 0; frame < 50; frame++)
        {
            processor.Process(input, output);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var frame = 0; frame < 50; frame++)
        {
            processor.Process(input, output);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void DamagedWeightsAreRefused()
    {
        var damaged = Path.Combine(Path.GetTempPath(), $"muted-{Guid.NewGuid():N}.f32");
        try
        {
            var bytes = File.ReadAllBytes(ModelFile("dpdfnet2_48khz_hr.f32"));
            bytes[1_000] ^= 1;
            File.WriteAllBytes(damaged, bytes);
            Assert.Throws<InvalidDataException>(() => new DpdfNetNative(StudioModel.DpdfNet2, damaged));
        }
        finally
        {
            File.Delete(damaged);
        }
    }

    [Fact]
    public void AClosedProcessorRefusesToRun()
    {
        var processor = Create("fast dpdfnet2");
        processor.Dispose();
        processor.Dispose();
        Assert.Throws<ObjectDisposedException>(() => processor.Process(new float[Frame], new float[Frame]));
    }

    [Theory]
    [InlineData("dpdfnet2_48khz_hr.f32")]
    [InlineData("dpdfnet8_48khz_hr.f32")]
    [InlineData("dpdfnet2_48khz_hr.onnx")]
    public void ModelShipsWithTheBuildAndMatchesItsChecksum(string name)
    {
        var model = ModelFile(name);
        Assert.True(File.Exists(model), $"Missing {model}");
        var expected = File.ReadAllText(model + ".sha256").Trim().Split(' ', 2)[0];
        using var stream = File.OpenRead(model);
        var actual = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream)).ToLowerInvariant();
        Assert.Equal(expected, actual);
    }

    [Theory]
    [MemberData(nameof(Models))]
    public void RemovesStationaryNoise(string name)
    {
        using var processor = Create(name);
        var random = new Random(42);
        var input = new float[Frame];
        var output = new float[Frame];
        double inputEnergy = 0, outputEnergy = 0;
        for (var frame = 0; frame < 200; frame++)
        {
            for (var index = 0; index < Frame; index++)
            {
                input[index] = (float)(((random.NextDouble() * 2d) - 1d) * 0.08d);
            }

            processor.Process(input, output);
            if (frame < 30)
            {
                continue;
            }

            inputEnergy += input.Sum(sample => sample * sample);
            outputEnergy += output.Sum(sample => sample * sample);
        }

        Assert.True(outputEnergy < inputEnergy * 0.15d, $"{name}: input={inputEnergy}, output={outputEnergy}");
    }

    [Theory]
    [MemberData(nameof(Models))]
    public void KeepsRealSpeechAndHasTheSharedDelay(string name)
    {
        using var processor = Create(name);
        var signal = SpeechFixture.Load();
        var output = new float[signal.Length];
        var frameOutput = new float[Frame];
        for (var frame = 0; frame < signal.Length / Frame; frame++)
        {
            processor.Process(signal.AsSpan(frame * Frame, Frame), frameOutput);
            frameOutput.CopyTo(output, frame * Frame);
        }

        // Real speech survives: the cleaned signal still lines up with the original.
        var start = Frame * 40;
        var lag = IDenoiser.LatencySamples;
        var kept = output.Skip(start + lag).Sum(sample => sample * sample) /
                   signal.Skip(start).Take(signal.Length - (start + lag)).Sum(sample => sample * sample);
        Assert.True(kept > 0.45f, $"{name}: only {kept:P0} of the speech energy survived.");
    }

    [Theory]
    [MemberData(nameof(Models))]
    public void DelayMatchesEveryOtherStudioVoiceModel(string name)
    {
        using var processor = Create(name);
        var signal = SpeechFixture.Load();
        var output = new float[signal.Length];
        var frameOutput = new float[Frame];
        for (var frame = 0; frame < signal.Length / Frame; frame++)
        {
            processor.Process(signal.AsSpan(frame * Frame, Frame), frameOutput);
            frameOutput.CopyTo(output, frame * Frame);
        }

        var bestLag = 0;
        var bestScore = double.MinValue;
        for (var lag = 0; lag <= Frame * 8; lag++)
        {
            double score = 0;
            for (var index = Frame * 40; index + lag < output.Length; index++)
            {
                score += signal[index] * output[index + lag];
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestLag = lag;
            }
        }

        Assert.Equal(IDenoiser.LatencySamples, bestLag);
    }

    [Theory]
    [MemberData(nameof(Models))]
    public void SpeechConfidenceRisesForVoiceAndStaysLowForNoise(string name)
    {
        using var processor = Create(name);
        var output = new float[Frame];
        var signal = SpeechFixture.Load();
        var confidence = 0f;
        var frames = signal.Length / Frame;
        for (var frame = 0; frame < frames; frame++)
        {
            processor.Process(signal.AsSpan(frame * Frame, Frame), output);
            if (frame > 30)
            {
                confidence += processor.SpeechConfidence;
            }
        }

        var speech = confidence / (frames - 31);

        processor.Reset();
        var random = new Random(11);
        var noise = new float[Frame];
        confidence = 0f;
        for (var frame = 0; frame < 140; frame++)
        {
            for (var index = 0; index < Frame; index++)
            {
                noise[index] = (float)(((random.NextDouble() * 2d) - 1d) * 0.05d);
            }

            processor.Process(noise, output);
            if (frame > 30)
            {
                confidence += processor.SpeechConfidence;
            }
        }

        var room = confidence / 109f;
        Assert.True(speech > room + 0.3f, $"{name}: speech {speech:0.00}, room {room:0.00}");
    }

    [Theory]
    [MemberData(nameof(Models))]
    public void ResetStartsFromTheTrainedNormalisationState(string name)
    {
        using var processor = Create(name);
        var signal = SpeechFixture.Load();
        var output = new float[Frame];
        for (var frame = 0; frame < 60; frame++)
        {
            processor.Process(signal.AsSpan(frame * Frame, Frame), output);
        }

        processor.Reset();
        using var fresh = Create(name);
        var first = new float[Frame];
        var second = new float[Frame];
        for (var frame = 0; frame < 40; frame++)
        {
            processor.Process(signal.AsSpan(frame * Frame, Frame), first);
            fresh.Process(signal.AsSpan(frame * Frame, Frame), second);
        }

        Assert.Equal(second, first);
    }

    [Theory]
    [MemberData(nameof(Models))]
    public void KeyClicksDoNotLookLikeSpeech(string name)
    {
        using var processor = Create(name);
        var random = new Random(5);
        var input = new float[Frame];
        var output = new float[Frame];
        var highest = 0f;
        for (var frame = 0; frame < 300; frame++)
        {
            Array.Clear(input);
            if (frame % 15 == 0)
            {
                // A sharp, decaying burst like a key or mouse click.
                for (var index = 0; index < 300; index++)
                {
                    input[index] = (float)(((random.NextDouble() * 2) - 1) * 0.2 * Math.Exp(-index / 40d));
                }
            }

            processor.Process(input, output);
            Assert.All(output, sample => Assert.InRange(sample, -1f, 1f));
            if (frame > 30)
            {
                highest = MathF.Max(highest, processor.SpeechConfidence);
            }
        }

        Assert.True(highest < 0.32f, $"Clicks reached a speech probability of {highest:0.00}.");
    }
}
