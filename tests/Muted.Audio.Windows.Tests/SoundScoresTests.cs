namespace Muted.Audio.Windows.Tests;

public sealed class SoundScoresTests
{
    /// <summary>The expected numbers come from pystoi 0.4.1 on the same samples.</summary>
    [Theory]
    [InlineData(0.1f, 0.7965)]
    [InlineData(0.5f, 0.5444)]
    public void IntelligibilityMatchesTheReferenceImplementation(float noiseGain, double expected)
    {
        var speech = SoundTestSet.Load("speech-1");
        var noise = SoundTestSet.Load("noise-rain-1");
        var noisy = speech.Select((sample, index) => sample + (noiseGain * noise[index % noise.Length])).ToArray();
        Assert.Equal(expected, SoundScores.Intelligibility(speech, noisy), 0.005);
    }

    [Fact]
    public void LostSpeechCountsThePiecesThatDisappeared()
    {
        var speech = SoundTestSet.Load("speech-2");
        Assert.Equal(0, SoundScores.LostSpeech(speech, speech));
        Assert.Equal(100, SoundScores.LostSpeech(speech, new float[speech.Length]));
        var halved = speech.ToArray();
        halved.AsSpan(speech.Length / 2).Clear();
        Assert.InRange(SoundScores.LostSpeech(speech, halved), 30, 70);
    }

    [Fact]
    public void FaithfulnessIgnoresVolumeAndHearsNoise()
    {
        var speech = SoundTestSet.Load("speech-3");
        var half = speech.Select(sample => sample * 0.5f).ToArray();
        Assert.True(SoundScores.Faithfulness(speech, half) > 80);
        var random = new Random(1);
        var noisy = speech.Select(sample => sample + ((random.NextSingle() - 0.5f) * 0.02f)).ToArray();
        Assert.InRange(SoundScores.Faithfulness(speech, noisy), 10, 40);
    }
}
