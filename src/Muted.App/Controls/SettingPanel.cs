using System.Windows;
using Panel = System.Windows.Controls.Panel;
using Size = System.Windows.Size;

namespace Muted.App.Controls;

/// <summary>
/// The name of a setting with its control at the right of it. A wide control, such as a slider
/// or a list, moves below the name when the window is too narrow for both.
/// </summary>
public sealed class SettingPanel : Panel
{
    private const double Gap = 16;
    private const double WideControl = 264;
    private const double LineHeight = 64;

    private bool _isBelow;
    private double _controlWidth;

    public static readonly DependencyProperty WideProperty = DependencyProperty.Register(
        nameof(Wide),
        typeof(bool),
        typeof(SettingPanel),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public bool Wide
    {
        get => (bool)GetValue(WideProperty);
        set => SetValue(WideProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (InternalChildren.Count != 2)
        {
            return default;
        }

        var name = InternalChildren[0];
        var control = InternalChildren[1];
        var width = availableSize.Width;
        var anyHeight = double.PositiveInfinity;
        name.Measure(new Size(double.PositiveInfinity, anyHeight));
        _isBelow = Wide && name.DesiredSize.Width + Gap + WideControl > width;
        if (_isBelow)
        {
            name.Measure(new Size(width, anyHeight));
            control.Measure(new Size(width, anyHeight));
            return new Size(width, name.DesiredSize.Height + control.DesiredSize.Height + (2.5 * Gap));
        }

        control.Measure(new Size(Wide ? WideControl : width, anyHeight));
        _controlWidth = Wide ? WideControl : control.DesiredSize.Width;
        var taken = _controlWidth > 0 ? _controlWidth + Gap : 0;
        name.Measure(new Size(Math.Max(0, width - taken), anyHeight));
        return new Size(
            double.IsInfinity(width) ? name.DesiredSize.Width + taken : width,
            Math.Max(LineHeight, Math.Max(name.DesiredSize.Height, control.DesiredSize.Height) + (1.5 * Gap)));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (InternalChildren.Count != 2)
        {
            return finalSize;
        }

        var name = InternalChildren[0];
        var control = InternalChildren[1];
        if (_isBelow)
        {
            name.Arrange(new Rect(0, Gap, finalSize.Width, name.DesiredSize.Height));
            control.Arrange(new Rect(0, name.DesiredSize.Height + (1.5 * Gap), finalSize.Width, control.DesiredSize.Height));
            return finalSize;
        }

        var left = finalSize.Width - _controlWidth;
        name.Arrange(new Rect(
            0,
            Math.Round((finalSize.Height - name.DesiredSize.Height) / 2),
            Math.Max(0, _controlWidth > 0 ? left - Gap : left),
            name.DesiredSize.Height));
        control.Arrange(new Rect(
            Math.Max(0, left),
            Math.Round((finalSize.Height - control.DesiredSize.Height) / 2),
            _controlWidth,
            control.DesiredSize.Height));
        return finalSize;
    }
}
