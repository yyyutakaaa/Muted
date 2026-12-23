using Muted.Core.Audio;
using Muted.Core.Dsp;

namespace Muted.Core.Tests;

/// <summary>How loud the others get you: the level of what is sent, and the word for it.</summary>
public sealed class LoudnessTests
{
    private const float Speech = 0.95f;

    private static float[] Tone(float db)
    {
        var amplitude = MathF.Pow(10f, db / 20f) * MathF.Sqrt(2f);
        return Enumerable.Range(0, 480).Select(index => amplitude * MathF.Sin(2f * MathF.PI * 1_000f * index / 48_000f)).ToArray();
    }

    private static SpeechLevel After(float db, float probability, int frames, SpeechLevel? level = null)
    {
        level ??= new SpeechLevel();
        for (var frame = 0; frame < frames; frame++)
        {
            level.Process(Tone(db), probability);
        }

        return level;
    }

    [Fact]
    public void ItMeasuresTheLevelOfYourSpeech() =>
        Assert.Equal(-18f, After(-18f, Speech, 400).LevelDb, 0.3f);

    [Fact]
    public void ItHasNoAnswerBeforeYouSpoke() =>
        Assert.True(float.IsNaN(After(-30f, 0.1f, 400).LevelDb));

    [Fact]
    public void APauseDoesNotPullItDown()
    {
        var level = After(-18f, Speech, 400);

        Assert.Equal(-18f, After(-70f, 0.02f, 1_000, level).LevelDb, 0.3f);
    }

    [Fact]
    public void ItFollowsALouderVoiceWithinSeconds()
    {
        var level = After(-30f, Speech, 400);

        Assert.InRange(After(-15f, Speech, 300, level).LevelDb, -19f, -14.5f);
    }

    [Theory]
    [InlineData(float.NaN, "")]
    [InlineData(-31f, "Quiet")]
    [InlineData(-22.1f, "Quiet")]
    [InlineData(-21.9f, "Good")]
    [InlineData(-18f, "Good")]
    [InlineData(-14.1f, "Good")]
    [InlineData(-13.9f, "Loud")]
    public void AWordSaysWhetherItIsRight(float level, string word) =>
        Assert.Equal(word, Loudness.Word(level, targetDb: -18f));

    [Fact]
    public void TheZoneMovesAlongWithTheTarget()
    {
        Assert.Equal("Good", Loudness.Word(-13f, targetDb: -12f));
        Assert.Equal((-22f, -14f), Loudness.Zone(-18f));
    }
}
