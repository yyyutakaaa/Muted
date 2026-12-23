namespace Muted.Audio.Windows.Meeting;

/// <summary>
/// A model that keeps one voice and removes the others. It works at 16 kHz in chunks of
/// 40 ms and looks 24 ms ahead, so it takes 64 ms of sound to give 40 ms back.
/// </summary>
internal interface IVoiceIsolator : IDisposable
{
    const int ChunkInput = 1_024;
    const int ChunkOutput = 640;

    /// <summary>Learns whose voice to keep from three seconds of it.</summary>
    void Learn(ReadOnlySpan<float> sample16k);

    /// <summary>Forgets the sound so far, not the voice.</summary>
    void Restart();

    /// <summary>
    /// Isolates one chunk. Every input starts 640 samples after the previous one, and the
    /// output is the isolated version of its first 640 samples.
    /// </summary>
    void Process(ReadOnlySpan<float> input, Span<float> output);
}
