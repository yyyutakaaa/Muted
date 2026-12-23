namespace Muted.Core.Audio;

/// <summary>Whether what you send is loud enough, in one word.</summary>
public static class Loudness
{
    /// <summary>Speech this close to the target sounds equally loud to whoever listens.</summary>
    private const float ZoneDb = 4f;

    public static (float Low, float High) Zone(float targetDb) => (targetDb - ZoneDb, targetDb + ZoneDb);

    /// <param name="levelDb">The level of your speech, or NaN when you did not speak yet.</param>
    public static string Word(float levelDb, float targetDb)
    {
        var (low, high) = Zone(targetDb);
        return float.IsNaN(levelDb) ? ""
            : levelDb < low ? "Quiet"
            : levelDb > high ? "Loud"
            : "Good";
    }
}
