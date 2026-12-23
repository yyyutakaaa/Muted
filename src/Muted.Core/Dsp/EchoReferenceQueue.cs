namespace Muted.Core.Dsp;

/// <summary>
/// Hands the echo canceller the speaker sound that belongs to each microphone frame.
/// </summary>
/// <remarks>
/// The canceller can only subtract an echo when it heard the speaker sound first, so the
/// reference may not fall behind. Windows delivers it in lumps, and every lump that comes
/// late leaves a little more waiting in the queue. This class measures how far the
/// reference runs behind the microphone and skips ahead when that is not just jitter. A
/// skip moves the echo path, which the filter has to learn again, so it stays rare.
/// <para>One thread writes and one other thread reads.</para>
/// </remarks>
public sealed class EchoReferenceQueue
{
    public const int FrameSize = EchoCanceller.FrameSize;

    // More than this can never be jitter from a sound card, so it is skipped at once.
    private const int MaximumLagFrames = 3;

    // A lag that never went below this many samples during a whole window is no jitter either.
    private const int WindowFrames = 100;
    private const int KeptLagSamples = FrameSize;

    private readonly FloatRingBuffer _buffer = new(FrameSize * 32);
    private int _smallestLag = int.MaxValue;
    private int _framesInWindow;
    private int _skips;
    private int _worstLag;

    /// <summary>How often the reference had fallen so far behind that part of it was skipped.</summary>
    public int Skips => Volatile.Read(ref _skips);

    /// <summary>The furthest the reference ran behind the microphone, jitter of one frame aside.</summary>
    public int WorstLagMilliseconds => Volatile.Read(ref _worstLag) * 10 / FrameSize;

    /// <summary>Adds speaker sound, on the capture thread.</summary>
    public void Write(ReadOnlySpan<float> samples) => _buffer.Write(samples);

    /// <summary>
    /// Fills <paramref name="frame"/> with the speaker sound for the microphone frame that
    /// was just taken, or with silence when nothing is playing.
    /// </summary>
    /// <param name="frame">One frame of <see cref="FrameSize"/> samples.</param>
    /// <param name="microphoneBacklog">
    /// How many microphone samples are still waiting. When the processing thread was held
    /// up both sides wait equally long, and then the reference is not late at all.
    /// </param>
    public void Read(Span<float> frame, int microphoneBacklog)
    {
        SkipLag(_buffer.Count - FrameSize - microphoneBacklog);

        if (_buffer.Count >= FrameSize)
        {
            _buffer.Read(frame);
        }
        else
        {
            // Nothing playing means no echo to cancel.
            frame.Clear();
        }
    }

    private void SkipLag(int lag)
    {
        _smallestLag = Math.Min(_smallestLag, lag);
        _framesInWindow++;

        if (lag > MaximumLagFrames * FrameSize)
        {
            Skip(lag);
        }
        else if (_framesInWindow < WindowFrames)
        {
            return;
        }
        else if (_smallestLag > KeptLagSamples)
        {
            Skip(_smallestLag);
        }

        _smallestLag = int.MaxValue;
        _framesInWindow = 0;
    }

    private void Skip(int lag)
    {
        _buffer.Discard(lag - KeptLagSamples);
        Volatile.Write(ref _skips, _skips + 1);
        Volatile.Write(ref _worstLag, Math.Max(_worstLag, lag));
    }
}
