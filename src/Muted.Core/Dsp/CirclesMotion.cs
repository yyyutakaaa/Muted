namespace Muted.Core.Dsp;

/// <summary>
/// The two circles of Muted and how they move. The left one is the microphone, the right one
/// is what goes out, and where they overlap is Muted: they lie over each other while noise
/// removal is on and stand apart while it is off. A voice runs along their edges as a wave.
/// Muting breaks the right one in two: the halves jump apart and spring back to a narrow
/// crack, and they snap together again when you are heard.
/// </summary>
/// <remarks>Everything is relative to the middle of the figure, for circles of a given radius.</remarks>
public sealed class CirclesMotion
{
    /// <summary>Points along the edge of one circle.</summary>
    public const int EdgePoints = 240;

    /// <summary>Points along the crack through the right circle, from bottom left to top right.</summary>
    public const int CrackPoints = 81;

    private const int Waves = 8;
    private const double WavesPerSecond = 5;

    /// <summary>The height of the highest wave, as a part of the radius.</summary>
    private const double WaveHeight = 0.058;
    private const double GapApart = 0.1;
    private const double Overlap = 0.8;
    private const double SlideSeconds = 0.16;
    private const double FadeSeconds = 0.12;

    /// <summary>The width of the crack at rest and how far it reaches, as a part of the radius.</summary>
    private const double CrackWidth = 0.13;
    private const double CrackReach = 1.2;
    private const double SmallestCrack = 3.4;

    /// <summary>How long the halves need to meet again, and how long until nothing springs.</summary>
    private const double CloseSeconds = 0.2;
    private const double CalmSeconds = 2.5;
    private const double Diagonal = 0.70710678118654752;
    private const double FillSeconds = 0.16;

    private readonly VoiceWave _microphone = new();
    private readonly VoiceWave _sent = new();
    private double _time;
    private bool _broken;
    private double _sinceMute = CalmSeconds;
    private double _openBefore;
    private double _alongBefore;

    /// <summary>0 when the circles stand apart, 1 when they lie over each other.</summary>
    public double Together { get; private set; }

    /// <summary>0 when you are heard, 1 when you are muted.</summary>
    public double Muted { get; private set; }

    /// <summary>True while the right circle is in two halves.</summary>
    public bool IsBroken => _broken || _sinceMute < CloseSeconds;

    /// <summary>0 when Muted is stopped and only two rings are left, 1 while it runs.</summary>
    public double Filled { get; private set; }

    /// <summary>True when the next frame would look the same as this one.</summary>
    public bool IsStill { get; private set; }

    /// <summary>How loud the microphone is right now, from 0 to 1.</summary>
    public double MicrophoneLevel => _microphone.Level;

    /// <summary>The width the circles take while they stand apart, waves included.</summary>
    public static double WidthFor(double radius) => radius * (4 + GapApart + (2.4 * WaveHeight));

    public static double HeightFor(double radius) => radius * (2 + (2.4 * WaveHeight));

    public void Step(double microphone, double sent, bool running, bool removesNoise, bool muted, double seconds)
    {
        // A stopped Muted slides apart into two rings. A broken circle fades as it is.
        var filled = running ? 1d : 0d;
        var together = running && removesNoise ? 1d : 0d;
        var broken = running ? muted : Filled > 0 && _broken;
        IsStill = _microphone.IsFlat && _sent.IsFlat
            && Filled == filled && Together == together
            && _broken == broken && Muted == (broken ? 1 : 0) && _sinceMute >= CalmSeconds;
        _time += seconds;
        _sinceMute += seconds;
        if (Filled == 0 && !running)
        {
            SettleCrack(false);
        }
        else if (_broken != broken)
        {
            // Someone can press again while the halves still move, so they go on from there.
            var (open, along) = (Open, Along);
            _broken = broken;
            _sinceMute = _openBefore = _alongBefore = 0;
            (_openBefore, _alongBefore) = (open - Open, along - Along);
        }

        _microphone.Step(microphone, seconds);
        _sent.Step(sent, seconds);
        Together = Approach(Together, together, seconds / SlideSeconds);
        Muted = Approach(Muted, _broken ? 1 : 0, seconds / FadeSeconds);
        Filled = Approach(Filled, filled, seconds / FillSeconds);
    }

    /// <summary>Skips the slide and the break: both circles are where they belong.</summary>
    public void Settle(bool running, bool removesNoise, bool muted)
    {
        Filled = running ? 1 : 0;
        Together = running && removesNoise ? 1 : 0;
        SettleCrack(running && muted);
        IsStill = false;
    }

    /// <summary>How far the middle of each circle is from the middle of the figure.</summary>
    public double Offset(double radius) => radius * (2 + GapApart - ((Overlap + GapApart) * Together)) / 2;

    /// <summary>
    /// The edge of the microphone. What Muted takes away never reaches the overlap, so there
    /// the edge follows what goes out.
    /// </summary>
    public void TraceMicrophone(Span<(double X, double Y)> edge, double radius, double strength = 1) =>
        Trace(edge, -Offset(radius), radius, strength, (ago, side) =>
            Mix(_microphone.At(ago), _sent.At(ago), Together * Smooth((side - 0.1) / 0.5)));

    /// <summary>The edge of what goes out. With noise removal off that is the microphone as it is.</summary>
    public void TraceSent(Span<(double X, double Y)> edge, double radius, double strength = 1) =>
        Trace(edge, Offset(radius), radius, strength, (ago, _) =>
            ((1 - Muted) * Mix(_microphone.At(ago), _sent.At(ago), Together)) + Ripple);

    /// <summary>
    /// The edge of one half along the crack, before <see cref="Shift"/> moves it. The microphone
    /// runs along it as a wave, so you see that it still hears you.
    /// </summary>
    /// <param name="side">1 for the half at the top left, -1 for the one at the bottom right.</param>
    public void TraceCrack(Span<(double X, double Y)> crack, double radius, int side, double strength = 1)
    {
        // Halves that have met lap over each other, or a thin line would stay between them.
        var lap = Open < 0.1 ? -0.012 * side : 0;
        var jagged = _broken ? 0.035 * Math.Exp(-_sinceMute / 0.5) : 0;
        for (var index = 0; index < crack.Length; index++)
        {
            var part = (double)index / (crack.Length - 1);
            var along = CrackReach * ((2 * part) - 1);
            var voice = 0.1 * strength * Muted * _microphone.At(VoiceWave.Memory * part);
            var across = (jagged * Math.Sin(7 * along)) + (voice * Math.Sin((9 * along) - (6 * _time))) + lap;
            crack[index] = Turn(along, across, radius, Offset(radius));
        }
    }

    /// <summary>How far a half is from where it belongs. Small circles get a crack you can still see.</summary>
    public (double X, double Y) Shift(double radius, int side) =>
        Turn(Along * side, Math.Max(CrackWidth, SmallestCrack / radius) / 2 * Math.Max(0, Open) * side, radius, 0);

    /// <summary>A point far behind one end of the crack, to close the shape of a half.</summary>
    public (double X, double Y) Behind(double radius, int side, bool atTheEnd) =>
        Turn(atTheEnd ? CrackReach : -CrackReach, 2.5 * side, radius, Offset(radius));

    /// <summary>How far the halves are apart: 1 is the crack at rest, and it springs past that first.</summary>
    private double Open => (_openBefore * Math.Exp(-_sinceMute / 0.05)) + (_broken
        ? 1 + (0.9 * Spring(3, 0.15)) - Math.Exp(-_sinceMute / 0.045)
        : Math.Pow(1 - Math.Min(1, _sinceMute / 0.11), 3));

    /// <summary>How far the halves slide past each other.</summary>
    private double Along => (_alongBefore * Math.Exp(-_sinceMute / 0.05))
        + (_broken ? 0.17 * Spring(2.2, 0.16, 0.2) : 0);

    /// <summary>The halves meet, and that runs around the edge once.</summary>
    private double Ripple => _broken || _sinceMute < 0.1 ? 0
        : 0.46 * Math.Max(0, Math.Exp(-(_sinceMute - 0.1) / 0.22) * Math.Sin(2 * Math.PI * 0.9 * (_sinceMute - 0.1)));

    private double Spring(double swingsPerSecond, double fadeSeconds, double start = 0) =>
        Math.Exp(-_sinceMute / fadeSeconds) * Math.Sin((2 * Math.PI * swingsPerSecond * _sinceMute) + start);

    private void SettleCrack(bool broken)
    {
        _broken = broken;
        Muted = broken ? 1 : 0;
        _sinceMute = CalmSeconds;
        _openBefore = _alongBefore = 0;
    }

    /// <summary>From along and across the crack to right and down.</summary>
    private static (double X, double Y) Turn(double along, double across, double radius, double right) =>
        (right + ((along - across) * radius * Diagonal), -(along + across) * radius * Diagonal);

    private void Trace(
        Span<(double X, double Y)> edge,
        double centre,
        double radius,
        double strength,
        Func<double, double, double> levelAt)
    {
        // The same sound runs along the top and the bottom, from left to right.
        var half = edge.Length / 2;
        Span<double> levels = stackalloc double[half + 1];
        for (var index = 0; index <= half; index++)
        {
            var side = -Math.Cos(Math.PI * index / half);
            levels[index] = levelAt(VoiceWave.Memory * (1 + side) / 2, side);
        }

        for (var index = 0; index < edge.Length; index++)
        {
            var angle = 2 * Math.PI * index / edge.Length;
            var phase = (Waves * angle) - (WavesPerSecond * _time);
            var wave = Math.Sin(phase) + (0.13 * Math.Cos(2 * phase));
            var distance = radius * (1 + (WaveHeight * strength * levels[Math.Abs(half - index)] * wave));
            edge[index] = (centre + (distance * Math.Cos(angle)), distance * Math.Sin(angle));
        }
    }

    private static double Approach(double now, double goal, double part) =>
        Math.Abs(goal - now) < 0.004 ? goal : now + ((goal - now) * (1 - Math.Exp(-part)));

    private static double Mix(double first, double second, double part) => first + ((second - first) * part);

    private static double Smooth(double part)
    {
        part = Math.Clamp(part, 0, 1);
        return part * part * (3 - (2 * part));
    }
}
