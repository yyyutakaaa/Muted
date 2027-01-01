namespace Muted.Core.Dsp;

/// <summary>
/// How high a wave stands for a sound, from 0 to 1, and how high it stood a moment ago. It
/// measures above the noise of the room, so a fan that hums all day draws nothing.
/// </summary>
public sealed class VoiceWave
{
    /// <summary>How far back <see cref="At"/> can look, in seconds.</summary>
    public const double Memory = 0.3;

    private const double SilenceDb = -66;
    private const double QuietestFloorDb = -52;
    private const double LoudestFirstFloorDb = -42;
    private const double AboveFloorDb = 9;
    private const double RangeDb = 32;
    private const double FloorFallsPerSecond = 12;
    private const double FloorRisesDbPerSecond = 1.5;
    private const double AttackSeconds = 0.05;
    private const double ReleaseSeconds = 0.14;
    private const double Flat = 0.004;

    /// <summary>Enough to remember that long on a screen of 500 Hz.</summary>
    private const int Moments = 160;

    private readonly double[] _times = new double[Moments];
    private readonly double[] _levels = new double[Moments];
    private double _floorDb = double.NaN;
    private double _time;
    private double _lastHeard = double.NegativeInfinity;
    private int _newest;

    public double Level => _levels[_newest];

    /// <summary>True once nothing in <see cref="Memory"/> is left to draw.</summary>
    public bool IsFlat => _time - _lastHeard > Memory + 0.1;

    /// <param name="sound">The level of the sound since the last step, 1 being the loudest there is.</param>
    /// <param name="seconds">The time since the last step.</param>
    public void Step(double sound, double seconds)
    {
        _time += seconds;
        var db = Math.Max(SilenceDb, 20 * Math.Log10(Math.Max(sound, 1e-7)));
        FollowFloor(db, seconds);

        var goal = double.IsNaN(_floorDb) ? 0 : Math.Clamp((db - Math.Max(QuietestFloorDb, _floorDb) - AboveFloorDb) / RangeDb, 0, 1);
        var level = Level;
        level += (goal - level) * (1 - Math.Exp(-seconds / (goal > level ? AttackSeconds : ReleaseSeconds)));
        if (goal == 0 && level < Flat)
        {
            level = 0;
        }

        _newest = (_newest + 1) % Moments;
        _times[_newest] = _time;
        _levels[_newest] = level;
        if (level > 0)
        {
            _lastHeard = _time;
        }
    }

    /// <summary>The level so many seconds ago.</summary>
    public double At(double secondsAgo)
    {
        var moment = _time - secondsAgo;
        var newer = _newest;
        for (var back = 0; back < Moments; back++)
        {
            var index = (_newest - back + Moments) % Moments;
            if (_times[index] <= moment)
            {
                var span = _times[newer] - _times[index];
                var part = span > 0 ? (moment - _times[index]) / span : 0;
                return _levels[index] + ((_levels[newer] - _levels[index]) * part);
            }

            newer = index;
        }

        return _levels[newer];
    }

    /// <summary>The noise of the room: it drops at once in a pause and creeps up slowly while you talk.</summary>
    private void FollowFloor(double db, double seconds)
    {
        if (double.IsNaN(_floorDb))
        {
            // Silence before the first sound only means that nothing has arrived yet. A loud
            // first sound is a voice, and no room is that noisy.
            _floorDb = db > SilenceDb ? Math.Min(db, LoudestFirstFloorDb) : double.NaN;
            return;
        }

        _floorDb = db < _floorDb
            ? _floorDb + ((db - _floorDb) * Math.Min(1, seconds * FloorFallsPerSecond))
            : Math.Min(db, _floorDb + (FloorRisesDbPerSecond * seconds));
    }
}
