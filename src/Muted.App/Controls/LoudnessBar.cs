using System.Windows;
using System.Windows.Media;
using Muted.Core.Audio;

using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Pen = System.Windows.Media.Pen;

namespace Muted.App.Controls;

/// <summary>How loud your speech is sent, with a frame around the levels that are right.</summary>
public sealed class LoudnessBar : FrameworkElement
{
    private const double QuietestDb = -40;
    private const double BarHeight = 6;

    public static readonly DependencyProperty LevelDbProperty = Drawn(nameof(LevelDb), typeof(double), double.NaN);
    public static readonly DependencyProperty GoalDbProperty = Drawn(nameof(GoalDb), typeof(double), -18d);
    public static readonly DependencyProperty VoiceBrushProperty = Drawn(nameof(VoiceBrush), typeof(Brush), Brushes.Gray);
    public static readonly DependencyProperty LineBrushProperty = Drawn(nameof(LineBrush), typeof(Brush), Brushes.Gray);
    public static readonly DependencyProperty OutlineBrushProperty = Drawn(nameof(OutlineBrush), typeof(Brush), Brushes.Gray);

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

    public Brush OutlineBrush
    {
        get => (Brush)GetValue(OutlineBrushProperty);
        set => SetValue(OutlineBrushProperty, value);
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

        var top = Math.Floor((ActualHeight - BarHeight) / 2);
        context.DrawRectangle(LineBrush, null, new Rect(0, top, width, BarHeight));
        if (!double.IsNaN(LevelDb))
        {
            context.DrawRectangle(VoiceBrush, null, new Rect(0, top, Position(LevelDb) * width, BarHeight));
        }

        var (lowest, highest) = Loudness.Zone((float)GoalDb);
        var left = Math.Round(Position(lowest) * width) + 0.5;
        var right = Math.Round(Position(highest) * width) - 0.5;
        if (right > left)
        {
            context.DrawRoundedRectangle(null, new Pen(OutlineBrush, 1), new Rect(left, 0.5, right - left, ActualHeight - 1), 2, 2);
        }
    }

    /// <summary>A level as part of the bar: 0 at −40 dB, 1 at full level.</summary>
    internal static double Position(double db) => double.IsNaN(db) ? 0 : Math.Clamp(1 - (db / QuietestDb), 0, 1);
}
