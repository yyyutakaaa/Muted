using System.IO;
using Muted.Audio.Windows.Meeting;
using Muted.Core.Audio;
using Muted.Core.Speech;

namespace Muted.Audio.Windows.Tests;

public sealed class MeetingVoiceTests
{
    private const int Frame = 480;

    /// <summary>Stands in for the model: gives the sound back at a fixed volume, after an optional wait.</summary>
    private sealed class FakeIsolator(float gain, Func<int>? waitMilliseconds = null) : IVoiceIsolator
    {
        public int Restarts { get; private set; }
        public int Chunks { get; private set; }
        public bool Disposed { get; private set; }

        public void Learn(ReadOnlySpan<float> sample16k)
        {
        }

        public void Restart() => Restarts++;

        public void Process(ReadOnlySpan<float> input, Span<float> output)
        {
            Chunks++;
            if (waitMilliseconds is not null)
            {
                Thread.Sleep(waitMilliseconds());
            }

            for (var index = 0; index < output.Length; index++)
            {
                output[index] = input[index] * gain;
            }
        }

        public void Dispose() => Disposed = true;
    }

    private static VoiceSample Sample { get; } = VoiceSample.FromRecording(
        Enumerable.Range(0, 200_000).Select(index => 0.2f * MathF.Sin(index * 0.03f)).ToArray())!;

    /// <summary>A second of sound with lows and highs that repeats without a seam.</summary>
    private static float[] Sound { get; } = Enumerable.Range(0, 48_000)
        .Select(index => (0.2f * MathF.Sin(MathF.Tau * 300 * index / 48_000f)) + (0.03f * MathF.Sin(MathF.Tau * 10_000 * index / 48_000f)))
        .ToArray();

    private static float[] Run(MeetingVoice meeting, int frames, Func<int, float> similarity, int from = 0)
    {
        var output = new float[frames * Frame];
        var (dry, wet, tone) = (new float[Frame], new float[Frame], new float[Frame]);
        for (var frame = 0; frame < frames; frame++)
        {
            var input = Sound.AsSpan((from + frame) % 100 * Frame, Frame).ToArray();
            meeting.Process(input, input, similarity(frame), frame % 40 == 0, dry, wet, tone);
            wet.CopyTo(output, frame * Frame);
        }

        return output;
    }

    private static float LargestStep(ReadOnlySpan<float> samples)
    {
        var largest = 0f;
        for (var index = 1; index < samples.Length; index++)
        {
            largest = Math.Max(largest, MathF.Abs(samples[index] - samples[index - 1]));
        }

        return largest;
    }

    [Fact]
    public void WithoutAnotherVoiceNothingIsComputedAndTheSoundIsOnlyLater()
    {
        var isolator = new FakeIsolator(0f);
        using var meeting = new MeetingVoice(() => isolator, inline: true);
        meeting.Configure(true, Sample);
        meeting.Restart();
        var output = Run(meeting, 100, _ => 0.8f);
        Assert.Equal(0, isolator.Chunks);
        Assert.Equal(Sound[..(20 * Frame)], output[MeetingVoice.DelaySamples..(MeetingVoice.DelaySamples + (20 * Frame))]);
        Assert.Equal(MeetingStatus.Listening, meeting.Status);
    }

    [Fact]
    public void TheIsolatedVoiceTakesOverWithoutMovingInTime()
    {
        using var meeting = new MeetingVoice(() => new FakeIsolator(1f), inline: true);
        meeting.Configure(true, Sample);
        meeting.Restart();
        var output = Run(meeting, 300, _ => 0.1f);
        Assert.Equal(MeetingStatus.Removing, meeting.Status);
        for (var index = MeetingVoice.DelaySamples; index < output.Length; index++)
        {
            Assert.Equal(Sound[(index - MeetingVoice.DelaySamples) % Sound.Length], output[index], 0.006f);
        }
    }

    [Fact]
    public void AnotherVoiceIsTakenOutAndTheModeRestsAfterHalfAMinute()
    {
        var isolator = new FakeIsolator(0f);
        using var meeting = new MeetingVoice(() => isolator, inline: true);
        meeting.Configure(true, Sample);
        meeting.Restart();

        // Someone else for two seconds. After that nothing is clearly them or clearly you: a
        // clear you would stop it at once here, because this model takes everything away.
        var output = Run(meeting, 4_000, frame => frame < 200 ? 0.1f : 0.3f);
        Assert.True(LargestStep(output) < 0.06f, $"A step of {LargestStep(output)} is a click.");
        var middle = output.AsSpan(1_000 * Frame, 100 * Frame);
        Assert.True(SoundScores.LevelDb(middle) < SoundScores.LevelDb(Sound) - 24, $"{SoundScores.LevelDb(middle):0} dB is left.");
        Assert.Equal(SoundScores.LevelDb(Sound), SoundScores.LevelDb(output.AsSpan(3_800 * Frame)), 0.1);
        Assert.Equal(MeetingStatus.Listening, meeting.Status);
        Assert.InRange(isolator.Chunks, 740, 800);
    }

    [Fact]
    public void TakingYourOwnVoiceAwayIsNoticed()
    {
        using var meeting = new MeetingVoice(() => new FakeIsolator(0f), inline: true);
        meeting.Configure(true, Sample);
        meeting.Restart();
        var output = Run(meeting, 1_000, frame => frame < 100 ? 0.1f : 0.8f);
        Assert.Equal(SoundScores.LevelDb(Sound), SoundScores.LevelDb(output.AsSpan(400 * Frame, 200 * Frame)), 0.1);
    }

    [Fact]
    public void AModelThatCannotKeepUpIsNeverWaitedForAndGivesUp()
    {
        // Fast while it is being checked, far too slow in the call.
        var calls = 0;
        using var meeting = new MeetingVoice(() => new FakeIsolator(0f, () => ++calls <= 16 ? 0 : 300));
        meeting.Configure(true, Sample);
        Assert.True(SpinWait.SpinUntil(() => meeting.IsReady, 10_000), meeting.Error);
        meeting.Restart();
        var started = DateTime.UtcNow;
        var output = Run(meeting, 200, _ => 0.1f);
        Assert.True((DateTime.UtcNow - started).TotalSeconds < 2);
        Assert.Equal(MeetingStatus.TooSlow, meeting.Status);
        Assert.False(meeting.IsReady);
        Assert.True(meeting.LateChunks > 0);
        Assert.Equal(SoundScores.LevelDb(Sound), SoundScores.LevelDb(output.AsSpan(100 * Frame)), 0.1);
    }

    [Fact]
    public void ASlowPcIsToldBeforeTheCall()
    {
        using var meeting = new MeetingVoice(() => new FakeIsolator(1f, () => 45));
        meeting.Configure(true, Sample);
        Assert.True(SpinWait.SpinUntil(() => meeting.Status == MeetingStatus.TooSlow, 10_000), meeting.Status.ToString());
        Assert.False(meeting.IsReady);
    }

    [Fact]
    public void SaysWhatItIsWaitingFor()
    {
        var isolator = new FakeIsolator(1f);
        using var meeting = new MeetingVoice(() => isolator, inline: true);
        Assert.Equal(MeetingStatus.Off, meeting.Status);
        meeting.Configure(true, null);
        Assert.Equal(MeetingStatus.NeedsVoice, meeting.Status);
        meeting.Configure(true, Sample);
        Assert.Equal(MeetingStatus.Listening, meeting.Status);
        meeting.Configure(false, Sample);
        Assert.Equal(MeetingStatus.Off, meeting.Status);
        Assert.True(isolator.Disposed);

        using var broken = new MeetingVoice(() => throw new FileNotFoundException("no model"), inline: true);
        broken.Configure(true, Sample);
        Assert.Equal(MeetingStatus.Unavailable, broken.Status);
        Assert.Equal("no model", broken.Error);
    }
}
