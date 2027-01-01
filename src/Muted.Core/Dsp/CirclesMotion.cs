namespace Muted.Core.Dsp;

/// <summary>
/// The two circles of Muted and how they move. The left one is the microphone, the right one
/// is what goes out, and where they overlap is Muted: they lie over each other while noise
/// removal is on and stand apart while it is off. A voice runs along their edges as a wave.
/// Muting rolls the colour of Muted over the right one until it is still.
/// </summary>
/// <remarks>Everything is relative to the middle of the figure, for circles of a given radius.</remarks>
public sealed class CirclesMotion
{
    /// <summary>Points along the edge of one circle.</summary>
    public const int EdgePoints = 240;

    /// <summary>Points along the front that rolls in when you mute.</summary>
    public const int FrontPoints = 64;

    private const int Waves = 8;
    private const double WavesPerSecond = 5;

    /// <summary>The height of the highest wave, as a part of the radius.</summary>
    private const double WaveHeight = 0.058;
    private const double GapApart = 0.1;
    private const double Overlap = 0.8;
    private const double SlideSeconds = 0.16;
    private const double RollSeconds = 0.2;
    private const double FillSeconds = 0.16;

    private readonly VoiceWave _microphone = new();
    private readonly VoiceWave _sent = new();
    private double _time;

    /// <summary>0 when the circles stand apart, 1 when they lie over each other.</summary>
    public double Together { get; private set; }

    /// <summary>0 when you are heard, 1 when the right circle is covered.</summary>
    public double Covered { get; private set; }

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
        // A stopped Muted slides apart into two rings. What covered the right circle fades with it.
        var filled = running ? 1d : 0d;
        var together = running && removesNoise ? 1d : 0d;
        var covered = running ? (muted ? 1d : 0d) : Filled > 0 ? Covered : 0;
        IsStill = _microphone.IsFlat && _sent.IsFlat
            && Filled == filled && Together == together && Covered == covered;
        _time += seconds;
        _microphone.Step(microphone, seconds);
        _sent.Step(sent, seconds);
        Together = Approach(Together, together, seconds / SlideSeconds);
        Covered = Filled > 0 ? Approach(Covered, covered, seconds / RollSeconds) : covered;
        Filled = Approach(Filled, filled, seconds / FillSeconds);
    }

    /// <summary>Skips the slide and the roll: both circles are where they belong.</summary>
    public void Settle(bool running, bool removesNoise, bool muted)
    {
        Filled = running ? 1 : 0;
        Together = running && removesNoise ? 1 : 0;
        Covered = running && muted ? 1 : 0;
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
        Trace(edge, Offset(radius), radius, strength * (1 - Covered), (ago, _) =>
            Mix(_microphone.At(ago), _sent.At(ago), Together));

    /// <summary>The wavy front of the cover, from top to bottom. Everything left of it is covered.</summary>
    public void TraceFront(Span<(double X, double Y)> front, double radius)
    {
        var x = Offset(radius) + (radius * 1.14 * ((2 * Covered) - 1));
        for (var index = 0; index < front.Length; index++)
        {
            var y = (2.2 * index / (front.Length - 1)) - 1.1;
            front[index] = (x + (radius * 0.078 * Math.Sin((7 * y) - (WavesPerSecond * _time))), y * radius);
        }
    }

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
