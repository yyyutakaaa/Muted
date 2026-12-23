namespace Muted.Core.Audio;

/// <summary>What the tray says when the microphone works again after an outage.</summary>
public static class MicrophoneNotice
{
    /// <param name="microphoneName">The microphone that is open now.</param>
    /// <param name="isStandIn">True when it is not the one the user chose.</param>
    /// <param name="isMuted">True when nobody hears it yet.</param>
    public static string Returned(string microphoneName, bool isStandIn, bool isMuted)
    {
        var notice = isStandIn
            ? $"Your own microphone is still gone, so Muted now uses {microphoneName}."
            : $"{microphoneName} is back. Muted is cleaning it again.";
        return isMuted ? notice + " You are still muted." : notice;
    }
}
