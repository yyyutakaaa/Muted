namespace Muted.Core.Audio;

/// <summary>
/// What the user asked for: should Muted run, and is the microphone muted. It is kept
/// apart from what the audio is doing right now, because Muted restarts its own audio
/// for a profile, a new default microphone or a device that came back. Such a restart
/// changes nothing here; only the user does.
/// </summary>
public sealed class MicrophoneIntent
{
    /// <summary>True from the moment the user starts Muted until the user stops it, also during an outage.</summary>
    public bool WantsRunning { get; private set; }

    public bool IsMuted { get; set; }

    /// <summary>The user starts Muted. This can mute the microphone, but never unmutes it.</summary>
    public void Start(bool startMuted)
    {
        WantsRunning = true;
        IsMuted |= startMuted;
    }

    /// <summary>
    /// The user stops Muted. A mute stays: the audio still runs for a moment, and stopping
    /// must not let that moment out.
    /// </summary>
    public void Stop() => WantsRunning = false;
}
