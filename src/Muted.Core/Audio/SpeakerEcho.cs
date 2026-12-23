namespace Muted.Core.Audio;

/// <summary>
/// Whether the sound you hear can end up in your microphone again. On speakers it does. With headphones there is nothing to remove, and an echo
/// canceller that runs anyway can only take something away from your voice.
/// </summary>
public static class SpeakerEcho
{
    // Many USB and Bluetooth headsets tell Windows that they are speakers, so the name is
    // the only thing left to go by.
    private static readonly string[] HeadphoneNames =
    [
        "headphone",
        "headset",
        "earphone",
        "earbud",
        "airpods",
        "hoofdtelefoon",
        "koptelefoon"
    ];

    public static bool SoundsLikeHeadphones(string? name) =>
        name is not null && HeadphoneNames.Any(word => name.Contains(word, StringComparison.OrdinalIgnoreCase));

    public static bool IsNeeded(AudioDeviceInfo? speakers) => speakers is { IsHeadphones: false };

    /// <summary>The line under the echo switch.</summary>
    public static string Hint(AudioDeviceInfo? speakers, bool enabled) => speakers switch
    {
        null => "There are no speakers to listen to.",
        { IsHeadphones: true } => "Not needed: you listen on headphones, and your microphone does not hear those.",
        _ when enabled => $"Takes the sound of {speakers.Name} out of your microphone.",
        _ => "Turn this on when you hear others through speakers, so they do not hear themselves."
    };
}
