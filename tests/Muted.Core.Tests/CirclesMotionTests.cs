using Muted.Core.Dsp;

namespace Muted.Core.Tests;

/// <summary>The circles on Home have to tell the truth about what goes in and what goes out.</summary>
public sealed class CirclesMotionTests
{
    private const double Radius = 100;
    private const double Frame = 1d / 30;

    [Fact]
    public void Silence_IsPerfectlyRoundAndStopsDrawing()
    {
        var circles = new CirclesMotion();
        circles.Settle(running: true, removesNoise: true, muted: false);

        Play(circles, seconds: 2, _ => 0, _ => 0);

        Assert.InRange(Unevenness(circles, sent: false), 0, 1e-9);
        Assert.InRange(Unevenness(circles, sent: true), 0, 1e-9);
        Assert.True(circles.IsStill);
    }

    [Fact]
    public void AFanStaysRoundAndAVoiceOverItMakesWaves()
    {
        var circles = new CirclesMotion();
        circles.Settle(running: true, removesNoise: true, muted: false);

        Play(circles, seconds: 4, Fan, _ => 0);
        Assert.InRange(Unevenness(circles, sent: false), 0, 1);

        Play(circles, seconds: 0.5, _ => 0.25, _ => 0.25);
        Assert.InRange(Unevenness(circles, sent: false), 3, 7);
        Assert.InRange(Unevenness(circles, sent: true), 3, 7);
        Assert.False(circles.IsStill);
    }

    [Fact]
    public void ALouderVoiceMakesHigherWaves()
    {
        double WavesFor(double sound)
        {
            var circles = new CirclesMotion();
            circles.Settle(running: true, removesNoise: true, muted: false);
            Play(circles, seconds: 1, _ => 0.002, _ => 0.002);
            Play(circles, seconds: 0.5, _ => sound, _ => sound);
            return Unevenness(circles, sent: true);
        }

        Assert.True(WavesFor(0.3) > WavesFor(0.05) + 1);
    }

    [Fact]
    public void NoiseThatIsTakenOut_MovesOnlyTheMicrophone()
    {
        var circles = new CirclesMotion();
        circles.Settle(running: true, removesNoise: true, muted: false);
        Play(circles, seconds: 1, _ => 0.002, _ => 0);

        Play(circles, seconds: 0.5, _ => 0.2, _ => 0);

        Assert.InRange(Unevenness(circles, sent: false), 3, 7);
        Assert.InRange(Unevenness(circles, sent: true), 0, 1e-9);

        // The overlap belongs to Muted: the noise does not get in there.
        var edge = new (double X, double Y)[CirclesMotion.EdgePoints];
        circles.TraceMicrophone(edge, Radius);
        Assert.Equal(Radius - circles.Offset(Radius), edge[0].X, 6);
    }

    [Fact]
    public void NoiseRemovalOff_PullsTheCirclesApartAndMovesThemAsOne()
    {
        var circles = new CirclesMotion();
        circles.Settle(running: true, removesNoise: true, muted: false);
        Assert.True(circles.Offset(Radius) < Radius);

        Play(circles, seconds: 1, _ => 0.002, _ => 0, removesNoise: false);
        Play(circles, seconds: 0.5, _ => 0.2, _ => 0, removesNoise: false);

        Assert.True(circles.Offset(Radius) > Radius);
        var (microphone, sent) = (new (double X, double Y)[CirclesMotion.EdgePoints], new (double X, double Y)[CirclesMotion.EdgePoints]);
        circles.TraceMicrophone(microphone, Radius);
        circles.TraceSent(sent, Radius);
        for (var point = 0; point < CirclesMotion.EdgePoints; point++)
        {
            Assert.Equal(microphone[point].X + (2 * circles.Offset(Radius)), sent[point].X, 6);
            Assert.Equal(microphone[point].Y, sent[point].Y, 6);
        }
    }

    [Fact]
    public void Muting_BreaksTheRightCircleAndLeavesTheMicrophoneMoving()
    {
        var circles = new CirclesMotion();
        circles.Settle(running: true, removesNoise: true, muted: false);
        Play(circles, seconds: 1, _ => 0.002, _ => 0.002);

        Play(circles, seconds: 2, _ => 0.25, _ => 0.25, muted: true);

        Assert.Equal(1, circles.Muted);
        Assert.True(circles.IsBroken);
        Assert.InRange(Crack(circles), 12, 14);
        Assert.InRange(Unevenness(circles, sent: true), 0, 1e-9);
        Assert.InRange(Unevenness(circles, sent: false), 2, 7);
    }

    [Fact]
    public void TheHalvesSpringApartAndMeetAgain()
    {
        var circles = new CirclesMotion();
        circles.Settle(running: true, removesNoise: true, muted: false);

        var widest = 0d;
        for (var frame = 0; frame < 30; frame++)
        {
            Play(circles, Frame, _ => 0, _ => 0, muted: true);
            widest = Math.Max(widest, Crack(circles));
        }

        Assert.InRange(widest, 15, 20);
        Assert.False(circles.IsStill);
        Play(circles, seconds: 3, _ => 0, _ => 0, muted: true);
        Assert.True(circles.IsStill);

        Play(circles, seconds: 0.3, _ => 0, _ => 0);
        Assert.False(circles.IsBroken);
        Play(circles, seconds: 3, _ => 0, _ => 0);
        Assert.InRange(Unevenness(circles, sent: true), 0, 0.01);
        Assert.True(circles.IsStill);
    }

    /// <summary>Push to talk flips this fast, and the halves go on from where they are.</summary>
    [Fact]
    public void PressingAgainHalfwayDoesNotJump()
    {
        var circles = new CirclesMotion();
        circles.Settle(running: true, removesNoise: true, muted: true);
        var crack = Crack(circles);
        for (var frame = 0; frame < 2000; frame++)
        {
            circles.Step(0, 0, running: true, removesNoise: true, muted: frame / 50 % 2 == 1, 0.001);
            Assert.InRange(Math.Abs(Crack(circles) - crack), 0, 1);
            crack = Crack(circles);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Stopping_SlidesApartIntoRingsAndThenStandsStill(bool muted)
    {
        var circles = new CirclesMotion();
        circles.Settle(running: true, removesNoise: true, muted);
        var (offset, filled) = (circles.Offset(Radius), circles.Filled);
        for (var frame = 0; frame < 12; frame++)
        {
            circles.Step(0, 0, running: false, removesNoise: true, muted, 1d / 60);

            // No jump: every frame goes a part of the way, and a broken circle fades as it is.
            Assert.InRange(circles.Offset(Radius) - offset, 0.1, 10);
            Assert.InRange(filled - circles.Filled, 0.001, 0.15);
            Assert.Equal(muted, circles.IsBroken);
            (offset, filled) = (circles.Offset(Radius), circles.Filled);
        }

        Play(circles, seconds: 2, _ => 0, _ => 0, muted: muted, running: false);

        Assert.Equal(0, circles.Filled);
        Assert.Equal(0, circles.Together);
        Assert.False(circles.IsBroken);
        Assert.True(circles.IsStill);
    }

    /// <summary>The same sound looks the same at 60 and at 240 frames a second.</summary>
    [Theory]
    [InlineData(144)]
    [InlineData(240)]
    [InlineData(500)]
    public void TheWaveDoesNotDependOnTheScreen(int rate)
    {
        static VoiceWave Speak(int framesPerSecond)
        {
            var wave = new VoiceWave();
            for (var frame = 0; frame < framesPerSecond; frame++)
            {
                var time = (double)frame / framesPerSecond;
                wave.Step(time < 0.5 ? 0.002 : 0.05 + (0.2 * (time - 0.5)), 1d / framesPerSecond);
            }

            return wave;
        }

        var (ordinary, fast) = (Speak(60), Speak(rate));
        foreach (var ago in new[] { 0, 0.1, 0.2, VoiceWave.Memory })
        {
            Assert.Equal(ordinary.At(ago), fast.At(ago), 0.03);
        }
    }

    [Fact]
    public void AWaveRunsFromLeftToRight()
    {
        var wave = new VoiceWave();
        wave.Step(0.002, 1);
        for (var frame = 0; frame < 3; frame++)
        {
            wave.Step(0.3, Frame);
        }

        Assert.True(wave.Level > 0.3);
        Assert.Equal(0, wave.At(0.2));
    }

    private static double Fan(int frame) => 0.006 + (0.002 * Math.Sin(frame * 2.3));

    private static void Play(
        CirclesMotion circles,
        double seconds,
        Func<int, double> microphone,
        Func<int, double> sent,
        bool removesNoise = true,
        bool muted = false,
        bool running = true)
    {
        for (var frame = 0; frame * Frame < seconds; frame++)
        {
            circles.Step(microphone(frame), sent(frame), running, removesNoise, muted, Frame);
        }
    }

    /// <summary>The room between the two halves.</summary>
    private static double Crack(CirclesMotion circles)
    {
        var (one, other) = (circles.Shift(Radius, 1), circles.Shift(Radius, -1));
        return (other.X + other.Y - one.X - one.Y) / Math.Sqrt(2);
    }

    /// <summary>How far the edge strays from a perfect circle at most.</summary>
    private static double Unevenness(CirclesMotion circles, bool sent)
    {
        var edge = new (double X, double Y)[CirclesMotion.EdgePoints];
        var centre = circles.Offset(Radius);
        if (sent)
        {
            circles.TraceSent(edge, Radius);
        }
        else
        {
            circles.TraceMicrophone(edge, Radius);
            centre = -centre;
        }

        return edge.Max(point => Math.Abs(Math.Sqrt(Math.Pow(point.X - centre, 2) + Math.Pow(point.Y, 2)) - Radius));
    }
}
