using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using Muted.Core.Dsp;

using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Point = System.Windows.Point;

namespace Muted.App.Controls;

/// <summary>
/// The last five seconds of sound: what the microphone heard on top, and under it what was
/// sent, at the same moments. What is in the first and not in the second is what Muted took
/// away. Without a <see cref="MicrophoneScope"/> only the lower one is drawn.
/// </summary>
/// <remarks>
/// It draws while sound flows, so it is kept cheap: thirty frames a second, one filled shape
/// for each lane. A stopped or hidden trace asks for no frames at all.
/// </remarks>
public sealed class VoiceTrace : FrameworkElement
{
    private const int Moments = 512;
    private const double FrameMilliseconds = 1000d / 30d;
    private const double QuietestDb = -60;

    /// <summary>Room above each lane for its name, so a loud voice never runs through the word.</summary>
    private const double NameHeight = 18;

    public static readonly DependencyProperty MicrophoneScopeProperty =
        DependencyProperty.Register(nameof(MicrophoneScope), typeof(WaveformScope), typeof(VoiceTrace));

    public static readonly DependencyProperty SentScopeProperty =
        DependencyProperty.Register(nameof(SentScope), typeof(WaveformScope), typeof(VoiceTrace));

    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive),
        typeof(bool),
        typeof(VoiceTrace),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MicrophoneBrushProperty = Colour(nameof(MicrophoneBrush));
    public static readonly DependencyProperty VoiceBrushProperty = Colour(nameof(VoiceBrush));
    public static readonly DependencyProperty LineBrushProperty = Colour(nameof(LineBrush));

    private readonly float[] _peaks = new float[Moments];
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _drawnAt;
    private bool _subscribed;

    public VoiceTrace()
    {
        IsHitTestVisible = false;
        Loaded += (_, _) => Subscribe(IsVisible);
        Unloaded += (_, _) => Subscribe(false);

        // Hidden in the tray means no frames at all, not frames nobody sees.
        IsVisibleChanged += (_, args) => Subscribe(args.NewValue is true);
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

    public Brush MicrophoneBrush
    {
        get => (Brush)GetValue(MicrophoneBrushProperty);
        set => SetValue(MicrophoneBrushProperty, value);
    }

    public Brush VoiceBrush
    {
        get => (Brush)GetValue(VoiceBrushProperty);
        set => SetValue(VoiceBrushProperty, value);
    }

    public Brush LineBrush
    {
        get => (Brush)GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    private static DependencyProperty Colour(string name) => DependencyProperty.Register(
        name,
        typeof(Brush),
        typeof(VoiceTrace),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    private void Subscribe(bool wanted)
    {
        if (wanted == _subscribed)
        {
            return;
        }

        _subscribed = wanted;
        if (wanted)
        {
            CompositionTarget.Rendering += OnRendering;
        }
        else
        {
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    private void OnRendering(object? sender, EventArgs eventArgs)
    {
        var now = _clock.Elapsed.TotalMilliseconds;
        if (IsActive && now - _drawnAt >= FrameMilliseconds)
        {
            _drawnAt = now;
            InvalidateVisual();
        }
    }

    protected override void OnRender(DrawingContext context)
    {
        if (ActualWidth < 8 || ActualHeight < (MicrophoneScope is null ? 8 : 4 * NameHeight))
        {
            return;
        }

        if (MicrophoneScope is not { } microphone)
        {
            DrawLane(context, SentScope, VoiceBrush, new Rect(0, 0, ActualWidth, ActualHeight));
            return;
        }

        var lane = Math.Floor(ActualHeight / 2);
        DrawLane(context, microphone, MicrophoneBrush, new Rect(0, NameHeight, ActualWidth, lane - NameHeight));
        context.DrawRectangle(LineBrush, null, new Rect(0, lane, ActualWidth, 1));
        DrawLane(context, SentScope, VoiceBrush, new Rect(0, lane + NameHeight, ActualWidth, lane - NameHeight));
    }

    private void DrawLane(DrawingContext context, WaveformScope? scope, Brush brush, Rect lane)
    {
        var centre = lane.Top + (lane.Height / 2);
        if (!IsActive || scope is null)
        {
            context.DrawRectangle(LineBrush, null, new Rect(lane.Left, Math.Floor(centre), lane.Width, 1));
            return;
        }

        scope.CopyTo(_peaks);
        var columns = Math.Clamp((int)lane.Width, 8, Moments);
        var step = lane.Width / (columns - 1);
        var half = (lane.Height / 2) - 4;
        var outline = new Point[columns * 2];
        for (var column = 0; column < columns; column++)
        {
            // Every column shows its loudest moment, so a short click never falls between two.
            var from = column * Moments / columns;
            var to = Math.Max(from + 1, (column + 1) * Moments / columns);
            var peak = 0f;
            for (var moment = from; moment < to; moment++)
            {
                peak = Math.Max(peak, _peaks[moment]);
            }

            var height = Math.Max(0.5, HeightOf(peak) * half);
            outline[column] = new Point(lane.Left + (column * step), centre - height);
            outline[^(column + 1)] = new Point(lane.Left + (column * step), centre + height);
        }

        var shape = new StreamGeometry();
        using (var stream = shape.Open())
        {
            stream.BeginFigure(outline[0], isFilled: true, isClosed: true);
            stream.PolyLineTo(outline[1..], isStroked: false, isSmoothJoin: false);
        }

        shape.Freeze();
        context.DrawGeometry(brush, null, shape);
    }

    /// <summary>A peak as part of the lane, on a scale of decibels: 0 at −60 dB, 1 at full level.</summary>
    internal static double HeightOf(float peak) =>
        peak <= 0 ? 0 : Math.Clamp(1 - (20 * Math.Log10(peak) / QuietestDb), 0, 1);
}
