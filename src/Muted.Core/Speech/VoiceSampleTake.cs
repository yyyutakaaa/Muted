namespace Muted.Core.Speech;

/// <summary>
/// How long to record someone for a <see cref="VoiceSample"/>. It counts speech, so a slow
/// start or a pause costs nothing.
/// </summary>
public static class VoiceSampleTake
{
    /// <summary>Someone who said too little by now is not going to.</summary>
    public const int MaximumSeconds = 30;

    // Frames of 10 ms. The sample itself is three seconds; the rest makes the voice profile steadier.
    private const int SpeechFramesNeeded = 800;
    private const float SpeechProbability = 0.6f;

    public const string ReadingText =
        "Good morning everyone, thanks for joining. I went through the notes from last week, and there are " +
        "three things I would like to talk about today. Let me start with the easy one, and then we will see how much time is left.";

    public static bool IsSpeech(float voiceProbability) => voiceProbability >= SpeechProbability;

    /// <summary>0 to 1.</summary>
    public static double Progress(int speechFrames) => Math.Clamp(speechFrames / (double)SpeechFramesNeeded, 0, 1);

    public static bool IsDone(int recordedFrames, int speechFrames) =>
        speechFrames >= SpeechFramesNeeded || recordedFrames >= MaximumSeconds * 100;
}
