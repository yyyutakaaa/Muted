using System.Windows;
using System.Windows.Media;
using Muted.Core.Audio;

using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;

namespace Muted.App.Controls;

/// <summary>How loud your speech is sent, with the levels that are right in purple.</summary>
public sealed class LoudnessBar : FrameworkElement
{
    private const double QuietestDb = -40;
    private const double BarHeight = 12;

    public static readonly DependencyProperty LevelDbProperty = Drawn(nameof(LevelDb), typeof(double), double.NaN);
    public static readonly DependencyProperty GoalDbProperty = Drawn(nameof(GoalDb), typeof(double), -18d);
    public static readonly DependencyProperty SentBrushProperty = Drawn(nameof(SentBrush), typeof(Brush), Brushes.Gray);
    public static readonly DependencyProperty TrackBrushProperty = Drawn(nameof(TrackBrush), typeof(Brush), Brushes.Gray);
    public static readonly DependencyProperty GoalBrushProperty = Drawn(nameof(GoalBrush), typeof(Brush), Brushes.Gray);

    public LoudnessBar()
    {
        IsHitTestVisible = false;
        Height = 16;
    }

    /// <summary>NaN before you spoke.</summary>
    public double LevelDb
    {
        get => (double)GetValue(LevelDbProperty);
        set => SetValue(LevelDbProperty, value);
    }

    public double GoalDb
    {
        get => (double)GetValue(GoalDbProperty);
        set => SetValue(GoalDbProperty, value);
    }

    public Brush SentBrush
    {
        get => (Brush)GetValue(SentBrushProperty);
        set => SetValue(SentBrushProperty, value);
    }

    public Brush TrackBrush
    {
        get => (Brush)GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public Brush GoalBrush
    {
        get => (Brush)GetValue(GoalBrushProperty);
        set => SetValue(GoalBrushProperty, value);
    }

    private static DependencyProperty Drawn(string name, Type type, object initial) => DependencyProperty.Register(
        name,
        type,
        typeof(LoudnessBar),
        new FrameworkPropertyMetadata(initial, FrameworkPropertyMetadataOptions.AffectsRender));

    protected override void OnRender(DrawingContext context)
    {
        var width = ActualWidth;
        if (width < 8)
        {
            return;
        }

        var bar = new Rect(0, Math.Floor((ActualHeight - BarHeight) / 2), width, BarHeight);
        context.PushClip(new RectangleGeometry(bar, BarHeight / 2, BarHeight / 2));
        context.DrawRectangle(TrackBrush, null, bar);
        if (!double.IsNaN(LevelDb))
        {
            var level = new Rect(bar.X, bar.Y, Position(LevelDb) * width, BarHeight);
            context.DrawRoundedRectangle(SentBrush, null, level, BarHeight / 2, BarHeight / 2);
        }

        var (lowest, highest) = Loudness.Zone((float)GoalDb);
        var left = Math.Round(Position(lowest) * width);
        var right = Math.Round(Position(highest) * width);
        if (right > left)
        {
            context.PushOpacity(0.6);
            context.DrawRectangle(GoalBrush, null, new Rect(left, bar.Y, right - left, BarHeight));
            context.Pop();
        }

        context.Pop();
    }

    /// <summary>A level as part of the bar: 0 at −40 dB, 1 at full level.</summary>
    internal static double Position(double db) => double.IsNaN(db) ? 0 : Math.Clamp(1 - (db / QuietestDb), 0, 1);
}
