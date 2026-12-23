using Muted.Audio.Windows.Dsp;
using Muted.Core.Audio;
using Muted.Core.Dsp;

namespace Muted.Audio.Windows.Tests;

public sealed class StudioVoiceHostTests
{
    private const int Frame = 480;

    /// <summary>Feeds frames, like the audio thread, until the host settles on a model.</summary>
    private static void RunUntilSettled(StudioVoiceHost host, StudioModel model, float[] signal, ref int position, float[]? record = null)
    {
        var output = new float[Frame];
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (host.ActiveModel != model || host.IsSwitching)
        {
            Assert.True(DateTime.UtcNow < deadline, $"Never settled on {model}; active {host.ActiveModel}, error {host.Error}.");
            Step(host, signal, ref position, output, record);
            Thread.Sleep(1);
        }
    }

    private static void Step(StudioVoiceHost host, float[] signal, ref int position, float[] output, float[]? record)
    {
        if (position + Frame > signal.Length)
        {
            position = 0;
        }

        host.Process(signal.AsSpan(position, Frame), new float[Frame], output);

        if (record is not null)
        {
            output.CopyTo(record, position);
        }

        position += Frame;
    }

    [Fact]
    public void SwitchingLoadsEachModelOnceAndSettles()
    {
        using var host = new StudioVoiceHost();
        var signal = SpeechFixture.Load();
        var position = 0;

        host.Request(StudioModel.DpdfNet8);
        RunUntilSettled(host, StudioModel.DpdfNet8, signal, ref position);
        Assert.Equal(1, host.Loads);

        host.Request(StudioModel.DpdfNet2);
        RunUntilSettled(host, StudioModel.DpdfNet2, signal, ref position);
        Assert.Equal(2, host.Loads);

        // Keep running: a settled host must not load anything more.
        var output = new float[Frame];
        for (var frame = 0; frame < 200; frame++)
        {
            Step(host, signal, ref position, output, null);
            host.Request(StudioModel.DpdfNet2);
        }

        Thread.Sleep(500);
        for (var frame = 0; frame < 50; frame++)
        {
            Step(host, signal, ref position, output, null);
        }

        Assert.Equal(2, host.Loads);
        Assert.Equal(StudioModel.DpdfNet2, host.ActiveModel);
        Assert.False(host.IsSwitching);
    }

    [Fact]
    public void RapidClicksEndOnTheLastChoiceWithoutPilingUpLoads()
    {
        using var host = new StudioVoiceHost();
        var signal = SpeechFixture.Load();
        var position = 0;
        host.Request(StudioModel.DpdfNet2);
        RunUntilSettled(host, StudioModel.DpdfNet2, signal, ref position);

        host.Request(StudioModel.DpdfNet8);
        host.Request(StudioModel.DpdfNet2);
        host.Request(StudioModel.DpdfNet8);
        RunUntilSettled(host, StudioModel.DpdfNet8, signal, ref position);

        // At most one load for the click that was in flight and one for the last click.
        Assert.InRange(host.Loads, 2, 3);
    }

    [Fact]
    public void TheVoiceKeepsGoingThroughASwitch()
    {
        var signal = SpeechFixture.Load();

        // Reference: Maximum alone over the same input.
        using var reference = DenoiserFactory.Create(StudioModel.DpdfNet8);
        var expected = new float[signal.Length];
        var frameOut = new float[Frame];
        for (var start = 0; start + Frame <= signal.Length; start += Frame)
        {
            reference.Process(signal.AsSpan(start, Frame), frameOut);
            frameOut.CopyTo(expected, start);
        }

        using var host = new StudioVoiceHost();
        host.Request(StudioModel.DpdfNet8);
        var position = 0;
        RunUntilSettled(host, StudioModel.DpdfNet8, new float[Frame * 4], ref position);

        // Start the speech from the top with a settled model, then switch halfway.
        host.Reset();
        var actual = new float[signal.Length];
        position = 0;
        var output = new float[Frame];
        var switchFrame = 60;
        for (var frame = 0; frame < signal.Length / Frame; frame++)
        {
            if (frame == switchFrame)
            {
                host.Request(StudioModel.DpdfNet2);
                Thread.Sleep(1_500);
            }

            Step(host, signal, ref position, output, actual);
        }

        // Every 50 ms window from the switch to the end still carries the voice,
        // measured against the same windows of the untouched reference.
        for (var start = switchFrame * Frame; start + (Frame * 5) <= signal.Length; start += Frame * 5)
        {
            var wanted = AudioMath.Rms(expected.AsSpan(start, Frame * 5));
            if (wanted < 0.01f)
            {
                continue;
            }

            var got = AudioMath.Rms(actual.AsSpan(start, Frame * 5));
            Assert.True(got > wanted * 0.4f, $"Dropout at {start / 48.0:0} ms: {got:0.0000} against {wanted:0.0000}.");
        }
    }

    [Fact]
    public void AModelThatCannotLoadIsNotRetriedInALoop()
    {
        var attempts = 0;
        using var host = new StudioVoiceHost(_ =>
        {
            Interlocked.Increment(ref attempts);
            throw new InvalidOperationException("broken model");
        });

        host.Request(StudioModel.DpdfNet8);
        Assert.True(SpinWait.SpinUntil(() => host.Error is not null, 10_000));
        var output = new float[Frame];
        for (var frame = 0; frame < 100; frame++)
        {
            Assert.False(host.Process(new float[Frame], new float[Frame], output));
            host.Request(StudioModel.DpdfNet8);
            Thread.Sleep(2);
        }

        Assert.Equal(1, attempts);
        Assert.Equal("broken model", host.Error);
        Assert.Null(host.ActiveModel);
    }

    /// <summary>A stand-in model that always answers with one value.</summary>
    private sealed class ConstantModel(float value) : IDenoiser
    {
        public string Id => "constant";

        public float SpeechConfidence => 1f;

        public int Calls { get; private set; }

        public void Process(ReadOnlySpan<float> input, Span<float> output)
        {
            Calls++;
            output.Fill(value);
        }

        public void Reset()
        {
        }

        public void Dispose()
        {
        }
    }

    private static readonly float[] Fallback = Enumerable.Repeat(0.2f, Frame).ToArray();

    private static float LargestStep(IReadOnlyList<float> samples)
    {
        var largest = 0f;
        for (var index = 1; index < samples.Count; index++)
        {
            largest = MathF.Max(largest, MathF.Abs(samples[index] - samples[index - 1]));
        }

        return largest;
    }

    private static StudioVoiceHost Settled(ConstantModel model, List<float> heard)
    {
        var host = new StudioVoiceHost(_ => model);
        host.Request(StudioModel.DpdfNet8);
        var output = new float[Frame];
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (host.ActiveModel is null)
        {
            Assert.True(DateTime.UtcNow < deadline, "The model never took over.");
            host.Process(new float[Frame], Fallback, output);
            heard.AddRange(output);
            Thread.Sleep(1);
        }

        return host;
    }

    [Fact]
    public void TheFirstModelFadesInOverTheStandardNoiseRemoval()
    {
        var heard = new List<float>();
        using var host = Settled(new ConstantModel(0.8f), heard);

        // It starts as RNNoise, ends as the model, and never jumps in between.
        Assert.Equal(0.2f, heard[0], 5);
        Assert.Equal(0.8f, heard[^1], 5);
        Assert.True(LargestStep(heard) < 0.001f, $"A jump of {LargestStep(heard):0.0000}.");
    }

    [Fact]
    public void SteppingAsideFadesToTheStandardNoiseRemovalWithinOneFrame()
    {
        var heard = new List<float>();
        var model = new ConstantModel(0.8f);
        using var host = Settled(model, heard);
        var calls = model.Calls;

        host.StepAside();
        var output = new float[Frame];
        Assert.False(host.Process(new float[Frame], Fallback, output));
        Assert.Equal(0.2f, output[^1], 5);
        Assert.True(LargestStep([heard[^1], .. output]) < 0.005f);
        Assert.Null(host.ActiveModel);

        // The model that was too heavy does not run again, not even unheard.
        for (var frame = 0; frame < 20; frame++)
        {
            Assert.False(host.Process(new float[Frame], Fallback, output));
            Assert.All(output, sample => Assert.Equal(0.2f, sample));
        }

        Assert.Equal(calls + 1, model.Calls);
    }

    [Fact]
    public void AModelThatStoppedAsideCanBeAskedForAgain()
    {
        var heard = new List<float>();
        using var host = Settled(new ConstantModel(0.8f), heard);
        var output = new float[Frame];
        host.StepAside();
        host.Process(new float[Frame], Fallback, output);

        host.Request(StudioModel.DpdfNet8);
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (host.ActiveModel != StudioModel.DpdfNet8)
        {
            Assert.True(DateTime.UtcNow < deadline, "The model never came back.");
            host.Process(new float[Frame], Fallback, output);
            Thread.Sleep(1);
        }
    }

    [Fact]
    public void AModelThatFailsHalfwayLeavesNoGap()
    {
        var failing = new FailingModel();
        using var host = new StudioVoiceHost(_ => failing);
        host.Request(StudioModel.DpdfNet8);
        var output = new float[Frame];
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (host.ActiveModel is null)
        {
            Assert.True(DateTime.UtcNow < deadline, "The model never took over.");
            host.Process(new float[Frame], Fallback, output);
            Thread.Sleep(1);
        }

        failing.Broken = true;
        Assert.False(host.Process(new float[Frame], Fallback, output));
        Assert.All(output, sample => Assert.Equal(0.2f, sample));
        Assert.Equal("broken", host.Error);
    }

    private sealed class FailingModel : IDenoiser
    {
        public bool Broken { get; set; }

        public string Id => "failing";

        public float SpeechConfidence => 1f;

        public void Process(ReadOnlySpan<float> input, Span<float> output)
        {
            if (Broken)
            {
                throw new InvalidOperationException("broken");
            }

            output.Fill(0.5f);
        }

        public void Reset()
        {
        }

        public void Dispose()
        {
        }
    }
}
