namespace Muted.Core.Dsp;

/// <summary>
/// Remembers one number per frame for a short while. The detectors hear a moment before the
/// cleaned sound of that moment comes out; this lines the two up. Allocates nothing.
/// </summary>
public sealed class DelayedValue
{
    private readonly float[] _values;
    private int _newest;

    /// <param name="longestDelay">How many frames back <see cref="Ago"/> may look.</param>
    public DelayedValue(int longestDelay)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(longestDelay);
        _values = new float[longestDelay + 1];
    }

    public void Push(float value)
    {
        _newest = (_newest + 1) % _values.Length;
        _values[_newest] = value;
    }

    /// <summary>The value pushed <paramref name="frames"/> frames before the newest one; 0 before the start.</summary>
    public float Ago(int frames)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frames);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(frames, _values.Length);
        return _values[(_newest - frames + _values.Length) % _values.Length];
    }

    public void Reset() => Array.Clear(_values);
}
