namespace Muted.Core.Dsp;

/// <summary>
/// The level of speech over the last seconds. Pauses do not count, so the number is about
/// your voice and not about how much you talk. Allocates nothing.
/// </summary>
public sealed class SpeechLevel
{
    private const float SpeechProbability = 0.7f;
    private const float SpeechFloorRms = 0.0025f;

    private readonly float _coefficient;
    private float _power;
    private bool _hasSpeech;

    /// <param name="frameRate">How often <see cref="Process"/> runs per second.</param>
    public SpeechLevel(float frameRate = 100f)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frameRate);
        _coefficient = 1f - MathF.Exp(-1f / (1.5f * frameRate));
    }

    /// <summary>In dBFS, or NaN as long as nobody spoke.</summary>
    public float LevelDb => _hasSpeech ? 10f * MathF.Log10(MathF.Max(_power, 1e-12f)) : float.NaN;

    public void Process(ReadOnlySpan<float> samples, float voiceProbability)
    {
        var rms = AudioMath.Rms(samples);
        if (!float.IsFinite(rms) || rms < SpeechFloorRms || !(voiceProbability > SpeechProbability))
        {
            return;
        }

        var power = rms * rms;
        _power = _hasSpeech ? _power + ((power - _power) * _coefficient) : power;
        _hasSpeech = true;
    }
}
