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
/// A new picture for every frame of the screen, whatever its rate, while there is something to
/// see. A hidden or stopped figure asks for no frames, and a silent one keeps its picture.
/// </remarks>
public sealed class VoiceCircles : FrameworkElement
{
    private const int Moments = 512;
    private const int MomentsPerStep = 3;
    private const double SecondsPerMoment = 0.01;
    private const double FirstStep = 1d / 60;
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
            (owner, _) => ((VoiceCircles)owner).Subscribe()));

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
    private readonly Point[] _outline = new Point[CirclesMotion.EdgePoints];
    private readonly Point[] _cover = new Point[CirclesMotion.FrontPoints + 2];
    private readonly CirclesMotion _motion = new();
    private TimeSpan? _steppedAt;
    private bool _subscribed;
    private (double Filled, double Together, double Covered, bool Speaking) _shown;
    private bool _arrives;

    public VoiceCircles()
    {
        IsHitTestVisible = false;
        Loaded += (_, _) => Subscribe();
        Unloaded += (_, _) => Subscribe(false);

        // Hidden in the tray means no frames at all, not frames nobody sees.
        IsVisibleChanged += (_, args) =>
        {
            _arrives |= args.NewValue is true;
            Subscribe();
        };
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
        _arrives = true;
        InvalidateVisual();
    }

    private static DependencyProperty Colour(string name) => DependencyProperty.Register(
        name,
        typeof(Brush),
        typeof(VoiceCircles),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// Starting, stopping, muting and the filter all slide and roll. Someone who opens the
    /// window finds the circles where they belong, and the noise of the room already known.
    /// </summary>
    private void Arrive()
    {
        if (!_arrives)
        {
            return;
        }

        _arrives = false;
        if (IsActive)
        {
            ReadScopes();
            for (var moment = MomentsPerStep; moment <= Moments; moment += MomentsPerStep)
            {
                Step(moment, MomentsPerStep * SecondsPerMoment);
            }
        }

        _motion.Settle(IsActive, RemovesNoise, IsMuted);
    }

    private void Step(int moment, double seconds) => _motion.Step(
        IsActive ? Loudness(_microphonePeaks, moment) : 0,
        IsActive ? Loudness(_sentPeaks, moment) : 0,
        IsActive,
        RemovesNoise,
        IsMuted,
        seconds);

    private void Subscribe() => Subscribe(IsLoaded && IsVisible);

    private void Subscribe(bool wanted)
    {
        if (wanted == _subscribed)
        {
            return;
        }

        _subscribed = wanted;
        _steppedAt = null;
        if (wanted)
        {
            CompositionTarget.Rendering += OnRendering;
        }
        else
        {
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    /// <summary>Windows calls this once for every frame that the screen is about to show.</summary>
    private void OnRendering(object? sender, EventArgs eventArgs)
    {
        var now = ((RenderingEventArgs)eventArgs).RenderingTime;
        if (now == _steppedAt)
        {
            return;
        }

        var passed = _steppedAt is { } before ? (now - before).TotalSeconds : FirstStep;
        _steppedAt = now;
        Arrive();
        ReadScopes();
        Step(Moments, Math.Clamp(passed, 0, LongestStep));
        var moves = SystemParameters.ClientAreaAnimation;
        if (!moves)
        {
            ShowWithoutAnimation();
        }
        else if (!_motion.IsStill)
        {
            InvalidateVisual();
        }

        // The two rings of a stopped Muted stand still, so they need no more frames.
        if (!IsActive && (!moves || _motion.IsStill))
        {
            Subscribe(false);
        }
    }

    /// <summary>Windows is set to show no animations: a ring says that you talk, and nothing moves.</summary>
    private void ShowWithoutAnimation()
    {
        _motion.Settle(IsActive, RemovesNoise, IsMuted);
        var shown = (_motion.Filled, _motion.Together, _motion.Covered, _motion.MicrophoneLevel > SpeakingLevel);
        if (shown != _shown)
        {
            _shown = shown;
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
        for (var moment = until - MomentsPerStep; moment < until; moment++)
        {
            energy += peaks[moment] * peaks[moment];
        }

        return Math.Sqrt(energy / MomentsPerStep);
    }

    protected override void OnRender(DrawingContext context)
    {
        var radius = Math.Min(ActualWidth / CirclesMotion.WidthFor(1), ActualHeight / CirclesMotion.HeightFor(1));
        if (radius < 4)
        {
            return;
        }

        Arrive();
        var middle = new Point(ActualWidth / 2, ActualHeight / 2);
        if (_motion.Filled < 1)
        {
            context.PushOpacity(1 - _motion.Filled);
            DrawRings(context, middle, radius);
            context.Pop();
        }

        if (_motion.Filled > 0)
        {
            context.PushOpacity(_motion.Filled);
            DrawCircles(context, middle, radius);
            context.Pop();
        }
    }

    private void DrawCircles(DrawingContext context, Point middle, double radius)
    {
        var moves = SystemParameters.ClientAreaAnimation;
        var strength = !moves ? 0 : radius < SmallRadius ? SmallStrength : 1;
        _motion.TraceMicrophone(_edge, radius, strength);
        var microphone = Shape(_edge, _outline, middle);
        _motion.TraceSent(_edge, radius, strength);
        var sent = Shape(_edge, _outline, middle);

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
        if (SystemParameters.HighContrast || (!moves && _shown.Speaking))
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
        _cover[^2] = new Point(middle.X - ActualWidth, middle.Y + _front[^1].Y);
        _cover[^1] = new Point(middle.X - ActualWidth, middle.Y + _front[0].Y);
        context.PushClip(Shape(_front, _cover, middle));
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
        var offset = _motion.Offset(radius);
        var ring = radius - (Thickness / 2);
        context.DrawEllipse(null, new Pen(MicrophoneRingBrush, Thickness), new Point(middle.X - offset, middle.Y), ring, ring);
        context.DrawEllipse(null, new Pen(SentRingBrush, Thickness), new Point(middle.X + offset, middle.Y), ring, ring);
    }

    /// <param name="points">Gets the line, and may already hold more points behind it.</param>
    private static StreamGeometry Shape((double X, double Y)[] line, Point[] points, Point middle)
    {
        for (var index = 0; index < line.Length; index++)
        {
            points[index] = new Point(middle.X + line[index].X, middle.Y + line[index].Y);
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
