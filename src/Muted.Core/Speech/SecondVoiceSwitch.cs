namespace Muted.Core.Speech;

/// <summary>
/// Decides when Meeting's voice isolation may work: only while someone else is around.
/// Left on all the time it can take your own voice away in an echoing room; used only after
/// another voice was heard, that hardly happens. One call per 10 ms frame.
/// </summary>
public sealed class SecondVoiceSwitch
{
    /// <summary>
    /// A voice less like yours than this is someone else. In our recordings another person
    /// scored below it in 45 of 47 checks, and you, in rooms with an echo, in 1 of 71.
    /// </summary>
    public const float SomeoneElseBelow = 0.25f;

    /// <summary>A voice at least this much like yours is you; nobody else came this close.</summary>
    public const float YouAbove = 0.35f;

    /// <summary>Taking away more than this while you talk means it holds you for someone else.</summary>
    public const float TooMuchRemovedDb = 10f;

    /// <summary>Half a minute without the other voice before it stops.</summary>
    public const int HoldFrames = 3_000;

    /// <summary>How long it steps back after taking your voice away.</summary>
    public const int StepBackFrames = 800;

    private int _holdLeft;
    private int _stepBackLeft;
    private bool _heardSomeoneElse;

    /// <summary>True while the isolation should be computing.</summary>
    public bool IsRunning => _holdLeft > 0;

    /// <summary>True while its result may be heard.</summary>
    public bool IsAudible => _holdLeft > 0 && _stepBackLeft == 0;

    public void Reset()
    {
        _holdLeft = 0;
        _stepBackLeft = 0;
        _heardSomeoneElse = false;
    }

    /// <param name="similarity">How much the latest speech sounds like you, or NaN when unknown.</param>
    /// <param name="fresh">True only on the frame after a new comparison.</param>
    /// <param name="removedDb">How much quieter the isolation made the last second.</param>
    public void Observe(float similarity, bool fresh, float removedDb)
    {
        _holdLeft = Math.Max(0, _holdLeft - 1);
        _stepBackLeft = Math.Max(0, _stepBackLeft - 1);
        if (!fresh || float.IsNaN(similarity))
        {
            return;
        }

        // One low score is often just an odd moment of yours. The other voice gives two.
        var someoneElse = similarity < SomeoneElseBelow;
        if (someoneElse && (_heardSomeoneElse || IsRunning))
        {
            _holdLeft = HoldFrames;
        }
        else if (similarity >= YouAbove && IsAudible && removedDb > TooMuchRemovedDb)
        {
            // It goes wrong here, so it needs a new reason to start again.
            _holdLeft = 0;
            _stepBackLeft = StepBackFrames;
        }

        _heardSomeoneElse = someoneElse;
    }
}
