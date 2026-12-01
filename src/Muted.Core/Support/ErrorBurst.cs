namespace Muted.Core.Support;

/// <summary>
/// Tells one stray error from a run of them. A single error in the window should not
/// take the microphone down with it; the same error over and over means the app can
/// no longer be trusted to carry on.
/// </summary>
public sealed class ErrorBurst(int limit, TimeSpan window)
{
    private readonly Queue<long> _moments = new();
    private readonly long _windowMilliseconds = (long)window.TotalMilliseconds;

    /// <summary>
    /// Counts an error at <paramref name="nowMilliseconds"/> and returns true once
    /// <c>limit</c> of them fell inside the window.
    /// </summary>
    public bool Register(long nowMilliseconds)
    {
        while (_moments.Count > 0 && nowMilliseconds - _moments.Peek() > _windowMilliseconds)
        {
            _moments.Dequeue();
        }

        _moments.Enqueue(nowMilliseconds);
        return _moments.Count >= limit;
    }

    /// <summary>True while the errors counted so far already reach the limit.</summary>
    public bool IsOver => _moments.Count >= limit;
}
