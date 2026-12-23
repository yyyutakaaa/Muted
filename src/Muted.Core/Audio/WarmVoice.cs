namespace Muted.Core.Audio;

/// <summary>
/// The warm voice as one amount. All the way up is the mix the old "Warm Radio" preset had;
/// halfway is half of each part of it.
/// </summary>
public static class WarmVoice
{
    private static readonly VoiceCharacterOptions Full = new(true, 0.75f, 0.7f, 0.7f, 0.6f, 0.35f);

    public static VoiceCharacterOptions At(float amount)
    {
        amount = float.IsFinite(amount) ? Math.Clamp(amount, 0f, 1f) : 0f;
        return new VoiceCharacterOptions(
            amount > 0f,
            Full.Warmth * amount,
            Full.Proximity * amount,
            Full.Smoothness * amount,
            Full.Compression * amount,
            Full.Saturation * amount);
    }

    /// <summary>Where a mix sits on the slider. One that was set part by part gets the average place.</summary>
    public static float AmountOf(VoiceCharacterOptions voice)
    {
        if (!voice.Enabled)
        {
            return 0f;
        }

        var sum = voice.Warmth + voice.Proximity + voice.Smoothness + voice.Compression + voice.Saturation;
        var full = Full.Warmth + Full.Proximity + Full.Smoothness + Full.Compression + Full.Saturation;
        return Math.Clamp(sum / full, 0f, 1f);
    }
}
