using Muted.Core.Audio;

namespace Muted.Core.Support;

/// <summary>Everything the line under Game, Everyday and Meeting depends on.</summary>
/// <param name="RemovesNoise">False when noise removal is switched off altogether.</param>
/// <param name="AiCleaner">False when someone switched the AI models off in Expert.</param>
/// <param name="Cleaner">Whether the model of this mode runs.</param>
/// <param name="SteppedDown">Something lighter stands in because the PC is busy.</param>
/// <param name="Meeting">What the extra model of Meeting is doing.</param>
public readonly record struct ModeState(
    SoundMode Mode,
    bool IsRunning = false,
    bool RemovesNoise = true,
    bool AiCleaner = true,
    StudioVoiceStatus Cleaner = StudioVoiceStatus.Off,
    bool SteppedDown = false,
    MeetingStatus Meeting = MeetingStatus.Off);

/// <summary>What the chosen mode is for, or what keeps it from working.</summary>
public static class ModeStatus
{
    public static string Hint(ModeState state)
    {
        if (!state.AiCleaner)
        {
            return "The AI cleaner is switched off in Expert, so these three sound the same.";
        }

        if (!state.IsRunning || !state.RemovesNoise)
        {
            return Purpose(state.Mode);
        }

        return state switch
        {
            { Cleaner: StudioVoiceStatus.Unavailable } =>
                "This cleaner could not start on your PC, so the standard noise removal does the work.",
            { SteppedDown: true } or { Cleaner: StudioVoiceStatus.Resting } =>
                "Your PC is busy, so something lighter cleans for now. It switches back by itself.",
            { Cleaner: StudioVoiceStatus.Loading } =>
                "Loading. The standard noise removal works until it is ready.",
            { Mode: SoundMode.Meeting, Meeting: MeetingStatus.Unavailable } =>
                "Meeting could not start on your PC, so Everyday does the cleaning.",
            { Mode: SoundMode.Meeting, Meeting: MeetingStatus.TooSlow } =>
                "Your PC cannot keep up with Meeting, so Everyday does the cleaning.",
            { Mode: SoundMode.Meeting, Meeting: MeetingStatus.Loading } =>
                "Loading. Everyday does the cleaning until Meeting is ready.",
            { Mode: SoundMode.Meeting, Meeting: MeetingStatus.Removing } =>
                "Taking out someone else's voice.",
            _ => Purpose(state.Mode)
        };
    }

    /// <summary>The mode does not do what you chose it for, and waiting will not help.</summary>
    public static bool IsProblem(ModeState state) =>
        state is { IsRunning: true, RemovesNoise: true, AiCleaner: true }
        && (state.Cleaner == StudioVoiceStatus.Unavailable
            || (state.Mode == SoundMode.Meeting && state.Meeting is MeetingStatus.TooSlow or MeetingStatus.Unavailable));

    private static string Purpose(SoundMode mode) => mode switch
    {
        SoundMode.Game => "Lighter cleaning, so your game keeps the processor.",
        SoundMode.Meeting => "Also takes out one other person in the room. Too heavy next to a game.",
        _ => "The best sound for one voice. Takes out noise, keyboards and room echo."
    };
}
