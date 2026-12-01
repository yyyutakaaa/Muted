namespace Muted.Core.Audio;

/// <summary>
/// How long to wait before the next attempt to bring a lost audio pipeline back.
/// The first attempts come quickly, because a replugged headset is back within
/// seconds. After that Muted keeps trying at a slow, steady pace for as long as it
/// takes: a microphone that returns after an hour still has to be picked up.
/// </summary>
public static class RecoveryBackoff
{
    /// <summary>The slow pace Muted settles on, in seconds.</summary>
    public const int SteadySeconds = 30;

    /// <summary>The wait before attempt number <paramref name="attempt"/>, counted from 0.</summary>
    public static TimeSpan Delay(int attempt)
    {
        // 1, 2, 4, 8 and 16 seconds, then every 30 seconds without an end.
        if (attempt < 0)
        {
            attempt = 0;
        }

        return attempt < 5
            ? TimeSpan.FromSeconds(1 << attempt)
            : TimeSpan.FromSeconds(SteadySeconds);
    }
}
