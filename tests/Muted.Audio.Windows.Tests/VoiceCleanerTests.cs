using Muted.Audio.Windows.Dsp;
using Muted.Audio.Windows.Engine;
using Muted.Audio.Windows.Meeting;
using Muted.Core.Audio;
using Muted.Core.Dsp;
using Muted.Core.Speech;

namespace Muted.Audio.Windows.Tests;

public sealed class VoiceCleanerTests
{
    private const int Frame = 480;

    /// <summary>Passes the microphone through at the shared delay, a little softer, so you can tell who cleaned.</summary>
    private sealed class MarkedDelay(float gain) : IDenoiser
    {
        private readonly SampleDelayLine _delay = new(IDenoiser.LatencySamples);

        public string Id => "marked";
        public float SpeechConfidence => 0.8f;

        public void Process(ReadOnlySpan<float> input, Span<float> output)
        {
            _delay.Process(input, output);
            AudioMath.ApplyGain(output, gain);
        }

        public void Reset() => _delay.Reset();

        public void Dispose()
        {
        }
    }

    private static readonly SuppressionOptions Studio = new(StudioVoice: true, StudioModel: StudioModel.DpdfNet2);

    private static float[] Tone(int frames) =>
        Enumerable.Range(0, frames * Frame).Select(index => 0.3f * MathF.Sin(index * 0.031f)).ToArray();

    private static void Settle(VoiceCleaner cleaner, StudioVoiceHost host, SuppressionOptions options, float[] signal)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        var frame = 0;
        while (host.ActiveModel is null || host.IsSwitching)
        {
            Assert.True(DateTime.UtcNow < deadline, host.Error);
            cleaner.Process(signal.AsSpan((frame++ % 50) * Frame, Frame), options, 0.1f, false);
            Thread.Sleep(1);
        }
    }

    /// <summary>The largest step between two samples, the size of the loudest click.</summary>
    private static float LargestStep(IReadOnlyList<float> samples) =>
        Enumerable.Range(1, samples.Count - 1).Max(index => MathF.Abs(samples[index] - samples[index - 1]));

    [Fact]
    public void WithoutStudioVoiceTheSoundIsOnlyRnnoiseLate()
    {
        using var rnnoise = new RnnoiseProcessor();
        using var host = new StudioVoiceHost(_ => new MarkedDelay(0.5f));
        var cleaner = new VoiceCleaner(rnnoise, host);
        var signal = Tone(20);
        for (var frame = 0; frame < 20; frame++)
        {
            cleaner.Process(signal.AsSpan(frame * Frame, Frame), new SuppressionOptions(), 0.1f, false);
        }

        Assert.Equal(RnnoiseProcessor.AlgorithmicDelaySamples, cleaner.LatencySamples);
        Assert.False(cleaner.StudioTimeline);
        Assert.Equal(signal[(17 * Frame)..(18 * Frame)], cleaner.Dry);
        Assert.Equal(0f, cleaner.EarlyProbability);
    }

    [Fact]
    public void StudioVoiceKeepsOneTimelineWhetherItsModelRunsOrNot()
    {
        using var rnnoise = new RnnoiseProcessor();
        var ready = new ManualResetEventSlim();
        using var host = new StudioVoiceHost(_ =>
        {
            ready.Wait();
            return new MarkedDelay(0.5f);
        });
        var cleaner = new VoiceCleaner(rnnoise, host);
        var signal = Tone(50);

        // Still loading: the standard noise removal cleans, already on Studio Voice's timeline.
        for (var frame = 0; frame < 20; frame++)
        {
            cleaner.Process(signal.AsSpan(frame * Frame, Frame), Studio, 0.1f, false);
        }

        Assert.False(cleaner.StudioActive);
        Assert.True(cleaner.StudioTimeline);
        Assert.Equal(IDenoiser.LatencySamples, cleaner.LatencySamples);
        Assert.Equal(signal[(14 * Frame)..(15 * Frame)], cleaner.Dry);

        ready.Set();
        Settle(cleaner, host, Studio, signal);
        for (var frame = 0; frame < 20; frame++)
        {
            cleaner.Process(signal.AsSpan(frame * Frame, Frame), Studio, 0.1f, false);
        }

        Assert.True(cleaner.StudioActive);
        Assert.Equal(IDenoiser.LatencySamples, cleaner.LatencySamples);
        Assert.Equal(signal[(14 * Frame)..(15 * Frame)], cleaner.Dry);
        Assert.Equal(signal[14 * Frame] * 0.5f, cleaner.Wet[0], 5);
        Assert.Equal(0.8f, cleaner.ConfirmProbability);
    }

    [Fact]
    public void SwitchingStudioVoiceOffFadesInsteadOfJumping()
    {
        using var rnnoise = new RnnoiseProcessor();
        using var host = new StudioVoiceHost(_ => new MarkedDelay(1f));
        var cleaner = new VoiceCleaner(rnnoise, host);

        // 50 frames hold a whole number of periods, so looping it adds no click of its own.
        var signal = Enumerable.Range(0, 50 * Frame).Select(index => 0.3f * MathF.Sin(index * MathF.Tau * 123.3333f / 24_000f * 3f)).ToArray();
        Settle(cleaner, host, Studio, signal);
        var heard = new List<float>();
        for (var frame = 0; frame < 50; frame++)
        {
            cleaner.Process(signal.AsSpan(frame * Frame, Frame), frame < 25 ? Studio : new SuppressionOptions(), 0.1f, false);
            if (frame is >= 20 and < 30)
            {
                heard.AddRange(cleaner.Dry);
            }
        }

        Assert.False(cleaner.StudioTimeline);
        Assert.True(LargestStep(heard) < 0.05f, $"A step of {LargestStep(heard)} is a click.");
    }

    [Fact]
    public void ABusyPcFallsBackToRnnoiseAndSaysSo()
    {
        using var rnnoise = new RnnoiseProcessor();
        using var host = new StudioVoiceHost(_ => new MarkedDelay(0.5f));
        var cleaner = new VoiceCleaner(rnnoise, host);
        var signal = Tone(50);
        Settle(cleaner, host, Studio, signal);
        Assert.False(cleaner.SteppedDown);

        for (var frame = 0; frame < 20 && !cleaner.SteppedDown; frame++)
        {
            cleaner.Process(signal.AsSpan(frame * Frame, Frame), Studio, 1.5f, true);
        }

        Assert.True(cleaner.SteppedDown);
        for (var frame = 0; frame < 20; frame++)
        {
            cleaner.Process(signal.AsSpan(frame * Frame, Frame), Studio, 0.1f, false);
        }

        Assert.Null(host.ActiveModel);
        Assert.False(cleaner.StudioActive);
        Assert.Equal(IDenoiser.LatencySamples, cleaner.LatencySamples);
    }

    [Fact]
    public void AChoiceToKeepTheModelIsRespectedOnABusyPc()
    {
        using var rnnoise = new RnnoiseProcessor();
        using var host = new StudioVoiceHost(_ => new MarkedDelay(0.5f));
        var cleaner = new VoiceCleaner(rnnoise, host);
        var signal = Tone(50);
        var options = Studio with { StudioAutoStepDown = false };
        Settle(cleaner, host, options, signal);
        for (var frame = 0; frame < 50; frame++)
        {
            cleaner.Process(signal.AsSpan(frame * Frame, Frame), options, 1.5f, true);
        }

        Assert.False(cleaner.SteppedDown);
        Assert.True(cleaner.StudioActive);
    }

    /// <summary>Removes everything, like the real model does with someone else's voice.</summary>
    private sealed class Silencer : IVoiceIsolator
    {
        public void Learn(ReadOnlySpan<float> sample16k)
        {
        }

        public void Restart()
        {
        }

        public void Process(ReadOnlySpan<float> input, Span<float> output) => output.Clear();

        public void Dispose()
        {
        }
    }

    [Fact]
    public void MeetingRunsOnItsOwnTimelineAndGivesItBack()
    {
        using var rnnoise = new RnnoiseProcessor();
        using var host = new StudioVoiceHost(_ => new MarkedDelay(0.9f));
        using var meeting = new MeetingVoice(() => new Silencer(), inline: true);
        var sample = VoiceSample.FromRecording(Tone(350));
        meeting.Configure(true, sample);
        var cleaner = new VoiceCleaner(rnnoise, host, meeting);
        var signal = Tone(50);
        Settle(cleaner, host, Studio, signal);
        var options = Studio with { Meeting = true, VoiceSample = sample };

        void Run(int frames, SuppressionOptions with, float similarity)
        {
            for (var frame = 0; frame < frames; frame++)
            {
                cleaner.Process(signal.AsSpan(frame % 50 * Frame, Frame), with, 0.1f, false, similarity, frame % 40 == 0);
            }
        }

        Run(50, options, 0.8f);
        Assert.True(cleaner.MeetingTimeline);
        Assert.Equal(IDenoiser.LatencySamples + MeetingVoice.DelaySamples, cleaner.LatencySamples);
        Assert.Equal(signal[(34 * Frame)..(35 * Frame)], cleaner.Dry);
        Assert.Equal(signal[34 * Frame] * 0.9f, cleaner.Wet[0], 5);
        Assert.Equal(0.8f, cleaner.ConfirmProbability);

        // Someone else: gone, and not back as room tone either.
        Run(200, options, 0.1f);
        var output = new float[Frame];
        cleaner.Mix(options, output);
        Assert.True(SoundScores.LevelDb(output) < SoundScores.LevelDb(signal) - 45);

        Run(50, Studio, 0.1f);
        Assert.False(cleaner.MeetingTimeline);
        Assert.Equal(IDenoiser.LatencySamples, cleaner.LatencySamples);
        Assert.Equal(signal[(44 * Frame)..(45 * Frame)], cleaner.Dry);
    }
}
