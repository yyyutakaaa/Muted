using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using Muted.Core.Dsp;

using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace Muted.App.Controls;

/// <summary>
/// What Muted does, drawn as two flat circles: the microphone on the left, what goes out on
/// the right, and Muted where they overlap. <see cref="CirclesMotion"/> decides how they move;
/// this only follows the sound and draws. Two empty rings mean that Muted is stopped.
/// </summary>
/// <remarks>
/// Thirty frames a second while there is something to see. A hidden or stopped figure asks for
/// no frames, and one that is silent keeps the picture it has.
/// </remarks>
public sealed class VoiceCircles : FrameworkElement
{
    private const int Moments = 512;
    private const int MomentsPerFrame = 3;
    private const double SecondsPerMoment = 0.01;
    private const double FrameSeconds = 1d / 30;
    private const double LongestStep = 0.05;
    private const double SpeakingLevel = 0.12;

    /// <summary>Below this radius a wave is too low to see, so small circles get higher ones.</summary>
    private const double SmallRadius = 48;
    private const double SmallStrength = 1.7;

    public static readonly DependencyProperty MicrophoneScopeProperty =
        DependencyProperty.Register(nameof(MicrophoneScope), typeof(WaveformScope), typeof(VoiceCircles));

    public static readonly DependencyProperty SentScopeProperty =
        DependencyProperty.Register(nameof(SentScope), typeof(WaveformScope), typeof(VoiceCircles));

    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive),
        typeof(bool),
        typeof(VoiceCircles),
        new FrameworkPropertyMetadata(
            false,
            FrameworkPropertyMetadataOptions.AffectsRender,
            (owner, _) => ((VoiceCircles)owner).OnActiveChanged()));

    public static readonly DependencyProperty RemovesNoiseProperty =
        DependencyProperty.Register(nameof(RemovesNoise), typeof(bool), typeof(VoiceCircles), new PropertyMetadata(true));

    public static readonly DependencyProperty IsMutedProperty =
        DependencyProperty.Register(nameof(IsMuted), typeof(bool), typeof(VoiceCircles));

    public static readonly DependencyProperty MicrophoneBrushProperty = Colour(nameof(MicrophoneBrush));
    public static readonly DependencyProperty SentBrushProperty = Colour(nameof(SentBrush));
    public static readonly DependencyProperty VoiceBrushProperty = Colour(nameof(VoiceBrush));
    public static readonly DependencyProperty CoveredBrushProperty = Colour(nameof(CoveredBrush));
    public static readonly DependencyProperty MicrophoneRingBrushProperty = Colour(nameof(MicrophoneRingBrush));
    public static readonly DependencyProperty SentRingBrushProperty = Colour(nameof(SentRingBrush));

    private readonly float[] _microphonePeaks = new float[Moments];
    private readonly float[] _sentPeaks = new float[Moments];
    private readonly (double X, double Y)[] _edge = new (double X, double Y)[CirclesMotion.EdgePoints];
    private readonly (double X, double Y)[] _front = new (double X, double Y)[CirclesMotion.FrontPoints];
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private CirclesMotion _motion = new();
    private double _steppedAt;
    private bool _subscribed;
    private bool _speaking;
    private bool _wasGoing;

    public VoiceCircles()
    {
        IsHitTestVisible = false;
        Loaded += (_, _) => Subscribe();
        Unloaded += (_, _) => Subscribe(false);

        // Hidden in the tray means no frames at all, not frames nobody sees.
        IsVisibleChanged += (_, _) => Subscribe();
    }

    public WaveformScope? MicrophoneScope
    {
        get => (WaveformScope?)GetValue(MicrophoneScopeProperty);
        set => SetValue(MicrophoneScopeProperty, value);
    }

    public WaveformScope? SentScope
    {
        get => (WaveformScope?)GetValue(SentScopeProperty);
        set => SetValue(SentScopeProperty, value);
    }

    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    public bool RemovesNoise
    {
        get => (bool)GetValue(RemovesNoiseProperty);
        set => SetValue(RemovesNoiseProperty, value);
    }

    public bool IsMuted
    {
        get => (bool)GetValue(IsMutedProperty);
        set => SetValue(IsMutedProperty, value);
    }

    public Brush MicrophoneBrush
    {
        get => (Brush)GetValue(MicrophoneBrushProperty);
        set => SetValue(MicrophoneBrushProperty, value);
    }

    public Brush SentBrush
    {
        get => (Brush)GetValue(SentBrushProperty);
        set => SetValue(SentBrushProperty, value);
    }

    public Brush VoiceBrush
    {
        get => (Brush)GetValue(VoiceBrushProperty);
        set => SetValue(VoiceBrushProperty, value);
    }

    /// <summary>The microphone under the cover while you are muted.</summary>
    public Brush CoveredBrush
    {
        get => (Brush)GetValue(CoveredBrushProperty);
        set => SetValue(CoveredBrushProperty, value);
    }

    public Brush MicrophoneRingBrush
    {
        get => (Brush)GetValue(MicrophoneRingBrushProperty);
        set => SetValue(MicrophoneRingBrushProperty, value);
    }

    public Brush SentRingBrush
    {
        get => (Brush)GetValue(SentRingBrushProperty);
        set => SetValue(SentRingBrushProperty, value);
    }

    /// <summary>Goes to where the sound of the last seconds ends, for a picture of this moment.</summary>
    internal void ShowNow()
    {
        Replay();
        Arrive();
        InvalidateVisual();
    }

    private static DependencyProperty Colour(string name) => DependencyProperty.Register(
        name,
        typeof(Brush),
        typeof(VoiceCircles),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    private void OnActiveChanged()
    {
        if (IsActive)
        {
            Replay();
        }

        Subscribe();
    }

    /// <summary>Hears the last five seconds again, so the noise of the room is known from the first frame.</summary>
    private void Replay()
    {
        _motion = new CirclesMotion();
        ReadScopes();
        for (var moment = MomentsPerFrame; moment <= Moments; moment += MomentsPerFrame)
        {
            _motion.Step(
                Loudness(_microphonePeaks, moment),
                Loudness(_sentPeaks, moment),
                removesNoise: false,
                muted: false,
                MomentsPerFrame * SecondsPerMoment);
        }

        _wasGoing = Array.Exists(_microphonePeaks, peak => peak > 0);
    }

    /// <summary>
    /// The circles slide together when Muted starts. Someone who comes back to the window
    /// finds them where they belong.
    /// </summary>
    private void Arrive()
    {
        if (_wasGoing)
        {
            _wasGoing = false;
            _motion.Settle(RemovesNoise, IsMuted);
        }
    }

    private void Subscribe() => Subscribe(IsLoaded && IsVisible && IsActive);

    private void Subscribe(bool wanted)
    {
        if (wanted == _subscribed)
        {
            return;
        }

        _subscribed = wanted;
        if (wanted)
        {
            _steppedAt = _clock.Elapsed.TotalSeconds;
            CompositionTarget.Rendering += OnRendering;
        }
        else
        {
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    private void OnRendering(object? sender, EventArgs eventArgs)
    {
        var now = _clock.Elapsed.TotalSeconds;
        var passed = now - _steppedAt;
        if (passed < FrameSeconds)
        {
            return;
        }

        _steppedAt = now;
        Arrive();
        ReadScopes();
        _motion.Step(
            Loudness(_microphonePeaks, Moments),
            Loudness(_sentPeaks, Moments),
            RemovesNoise,
            IsMuted,
            Math.Min(passed, LongestStep));
        if (!SystemParameters.ClientAreaAnimation)
        {
            ShowWithoutAnimation();
        }
        else if (!_motion.IsStill)
        {
            InvalidateVisual();
        }
    }

    /// <summary>Windows is set to show no animations: a ring says that you talk, and nothing moves.</summary>
    private void ShowWithoutAnimation()
    {
        var (together, covered) = (_motion.Together, _motion.Covered);
        _motion.Settle(RemovesNoise, IsMuted);
        var speaking = _motion.MicrophoneLevel > SpeakingLevel;
        if (speaking != _speaking || together != _motion.Together || covered != _motion.Covered)
        {
            _speaking = speaking;
            InvalidateVisual();
        }
    }

    private void ReadScopes()
    {
        Array.Clear(_microphonePeaks);
        Array.Clear(_sentPeaks);
        MicrophoneScope?.CopyTo(_microphonePeaks);
        SentScope?.CopyTo(_sentPeaks);
    }

    private static double Loudness(float[] peaks, int until)
    {
        var energy = 0d;
        for (var moment = until - MomentsPerFrame; moment < until; moment++)
        {
            energy += peaks[moment] * peaks[moment];
        }

        return Math.Sqrt(energy / MomentsPerFrame);
    }

    protected override void OnRender(DrawingContext context)
    {
        var radius = Math.Min(ActualWidth / CirclesMotion.WidthFor(1), ActualHeight / CirclesMotion.HeightFor(1));
        if (radius < 4)
        {
            return;
        }

        var middle = new Point(ActualWidth / 2, ActualHeight / 2);
        if (!IsActive)
        {
            DrawRings(context, middle, radius);
            return;
        }

        Arrive();
        var moves = SystemParameters.ClientAreaAnimation;
        var strength = !moves ? 0 : radius < SmallRadius ? SmallStrength : 1;
        _motion.TraceMicrophone(_edge, radius, strength);
        var microphone = Shape(_edge, middle);
        _motion.TraceSent(_edge, radius, strength);
        var sent = Shape(_edge, middle);

        context.DrawGeometry(MicrophoneBrush, null, microphone);
        context.DrawGeometry(SentBrush, null, sent);
        context.PushClip(microphone);
        context.DrawGeometry(VoiceBrush, null, sent);
        context.Pop();
        if (_motion.Covered > 0)
        {
            DrawCover(context, middle, radius, microphone, sent);
        }

        // A contrast theme has no soft colours to tell the circles apart, so it gets outlines.
        if (SystemParameters.HighContrast || (!moves && _speaking))
        {
            context.DrawGeometry(null, new Pen(MicrophoneRingBrush, 3), microphone);
        }

        if (SystemParameters.HighContrast)
        {
            context.DrawGeometry(null, new Pen(SentRingBrush, 3), sent);
        }
    }

    private void DrawCover(DrawingContext context, Point middle, double radius, Geometry microphone, Geometry sent)
    {
        _motion.TraceFront(_front, radius);
        context.PushClip(Shape(_front, middle, left: middle.X - ActualWidth));
        context.DrawGeometry(VoiceBrush, null, sent);
        context.Pop();
        context.PushClip(microphone);
        context.PushOpacity(_motion.Covered);
        context.DrawGeometry(CoveredBrush, null, sent);
        context.Pop();
        context.Pop();
    }

    private void DrawRings(DrawingContext context, Point middle, double radius)
    {
        const double Thickness = 2;
        var offset = new CirclesMotion().Offset(radius);
        var ring = radius - (Thickness / 2);
        context.DrawEllipse(null, new Pen(MicrophoneRingBrush, Thickness), new Point(middle.X - offset, middle.Y), ring, ring);
        context.DrawEllipse(null, new Pen(SentRingBrush, Thickness), new Point(middle.X + offset, middle.Y), ring, ring);
    }

    /// <param name="left">For an open line: how far to the left the shape behind it goes.</param>
    private static StreamGeometry Shape((double X, double Y)[] line, Point middle, double? left = null)
    {
        var points = new List<Point>(line.Length + 2);
        points.AddRange(line.Select(point => new Point(middle.X + point.X, middle.Y + point.Y)));
        if (left is { } edge)
        {
            points.Add(new Point(edge, points[^1].Y));
            points.Add(new Point(edge, points[0].Y));
        }

        var shape = new StreamGeometry();
        using (var stream = shape.Open())
        {
            stream.BeginFigure(points[0], isFilled: true, isClosed: true);
            stream.PolyLineTo(points, isStroked: true, isSmoothJoin: true);
        }

        shape.Freeze();
        return shape;
    }
}
