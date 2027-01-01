using System.Windows;
using System.Windows.Media;

using Brush = System.Windows.Media.Brush;
using Pen = System.Windows.Media.Pen;

namespace Muted.App.Controls;

/// <summary>Fades a window out, except for the part the tour is about.</summary>
public sealed class Spotlight : FrameworkElement
{
    private const double Corner = 12;
    private const double Strength = 0.84;

    public static readonly DependencyProperty HoleProperty = DependencyProperty.Register(
        nameof(Hole), typeof(Rect), typeof(Spotlight), new FrameworkPropertyMetadata(default(Rect), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShadeProperty = DependencyProperty.Register(
        nameof(Shade), typeof(Brush), typeof(Spotlight), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RingProperty = DependencyProperty.Register(
        nameof(Ring), typeof(Brush), typeof(Spotlight), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>What stays as it is; a hole without a size fades everything.</summary>
    public Rect Hole
    {
        get => (Rect)GetValue(HoleProperty);
        set => SetValue(HoleProperty, value);
    }

    public Brush? Shade
    {
        get => (Brush?)GetValue(ShadeProperty);
        set => SetValue(ShadeProperty, value);
    }

    public Brush? Ring
    {
        get => (Brush?)GetValue(RingProperty);
        set => SetValue(RingProperty, value);
    }

    protected override void OnRender(DrawingContext context)
    {
        var shape = new GeometryGroup { FillRule = FillRule.EvenOdd };
        shape.Children.Add(new RectangleGeometry(new Rect(RenderSize)));
        var hasHole = Hole is { Width: > 0, Height: > 0 };
        if (hasHole)
        {
            shape.Children.Add(new RectangleGeometry(Hole, Corner, Corner));
        }

        context.PushOpacity(Strength);
        context.DrawGeometry(Shade, null, shape);
        context.Pop();
        if (hasHole)
        {
            context.DrawRoundedRectangle(null, new Pen(Ring, 2), Hole, Corner, Corner);
        }
    }
}
