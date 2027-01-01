using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Point = System.Windows.Point;
using ToolTip = System.Windows.Controls.ToolTip;

namespace Muted.App.Controls;

/// <summary>
/// The short explanation of a setting. It comes up when the pointer has been still on the tile
/// for a moment, or when the keyboard gets there, so the page itself stays quiet. A normal
/// tooltip also opens while you are still moving, and never for the keyboard here, because the
/// tile itself does not take the focus.
/// </summary>
public static class HoverHelp
{
    internal static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(600);

    /// <summary>The explanation goes below the first line of a tile, not below a tall tile.</summary>
    private const double FirstLine = 64;
    private const double Edge = 16;

    public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached(
        "Text",
        typeof(string),
        typeof(HoverHelp),
        new PropertyMetadata(string.Empty, OnTextChanged));

    /// <summary>A second line with how it is going right now, such as "34 dB removed".</summary>
    public static readonly DependencyProperty StatusProperty = DependencyProperty.RegisterAttached(
        "Status",
        typeof(string),
        typeof(HoverHelp),
        new PropertyMetadata(string.Empty, OnTextChanged));

    private static readonly DependencyProperty IsWatchedProperty = DependencyProperty.RegisterAttached(
        "IsWatched",
        typeof(bool),
        typeof(HoverHelp),
        new PropertyMetadata(false));

    private static DispatcherTimer? _timer;
    private static ToolTip? _tip;
    private static FrameworkElement? _tile;
    private static Point _pointer;

    public static string GetText(DependencyObject element) => (string)element.GetValue(TextProperty);

    public static void SetText(DependencyObject element, string value) => element.SetValue(TextProperty, value);

    public static string GetStatus(DependencyObject element) => (string)element.GetValue(StatusProperty);

    public static void SetStatus(DependencyObject element, string value) => element.SetValue(StatusProperty, value);

    /// <summary>What is on the screen now, or null.</summary>
    internal static string? Shown => _tip is { IsOpen: true } ? _tip.Content as string : null;

    private static void OnTextChanged(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        if (target is not FrameworkElement tile)
        {
            return;
        }

        if (ReferenceEquals(tile, _tile) && _tip is { IsOpen: true })
        {
            _tip.Content = Words(tile);
        }

        if ((bool)tile.GetValue(IsWatchedProperty))
        {
            return;
        }

        tile.SetValue(IsWatchedProperty, true);
        tile.MouseMove += OnMouseMove;
        tile.MouseLeave += (_, _) => Hide();
        tile.PreviewMouseDown += (_, _) => Hide();
        tile.PreviewMouseWheel += (_, _) => Hide();
        tile.GotKeyboardFocus += OnGotKeyboardFocus;
        tile.LostKeyboardFocus += (_, _) => Hide();
        tile.Unloaded += (_, _) => Hide();
    }

    private static void OnMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        var tile = (FrameworkElement)sender;
        var pointer = e.GetPosition(tile);

        // WPF also sends this when only the page below the pointer changed.
        if (ReferenceEquals(tile, _tile) && (pointer == _pointer || Shown is not null))
        {
            return;
        }

        if (e.LeftButton == MouseButtonState.Pressed || HasOwnToolTip(e.OriginalSource as DependencyObject, tile))
        {
            Hide();
            return;
        }

        Wait(tile, pointer);
    }

    private static void OnGotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        // A click also moves the focus, and then the pointer already takes care of it.
        if (InputManager.Current.MostRecentInputDevice is KeyboardDevice)
        {
            Wait((FrameworkElement)sender, new Point(32, 0));
        }
    }

    private static void Wait(FrameworkElement tile, Point pointer)
    {
        Hide();
        if (Words(tile).Length == 0)
        {
            return;
        }

        _tile = tile;
        _pointer = pointer;
        if (_timer is null)
        {
            _timer = new DispatcherTimer { Interval = Delay };
            _timer.Tick += (_, _) => Show();
        }

        _timer.Start();
    }

    private static void Show()
    {
        _timer?.Stop();
        if (_tile is not { IsVisible: true } tile)
        {
            return;
        }

        if (_tip is null)
        {
            _tip = new ToolTip { Placement = PlacementMode.Relative };
            _tip.SizeChanged += (_, _) => Place();
        }

        _tip.Content = Words(tile);
        _tip.PlacementTarget = tile;
        _tip.VerticalOffset = Math.Min(tile.ActualHeight, FirstLine) - 6;
        Place();
        _tip.IsOpen = true;
    }

    /// <summary>Below the pointer, and inside the window.</summary>
    private static void Place()
    {
        if (_tip is null || _tile is null || Window.GetWindow(_tile)?.Content is not FrameworkElement page)
        {
            return;
        }

        var space = page.ActualWidth - _tile.TranslatePoint(default, page).X - _tip.ActualWidth - Edge;
        _tip.HorizontalOffset = Math.Max(0, Math.Min(_pointer.X - Edge, space));
    }

    private static void Hide()
    {
        _timer?.Stop();
        _tile = null;
        if (_tip is not null)
        {
            _tip.IsOpen = false;
        }
    }

    private static string Words(DependencyObject tile) =>
        string.Join(Environment.NewLine, new[] { GetText(tile), GetStatus(tile) }.Where(line => !string.IsNullOrWhiteSpace(line)));

    /// <summary>A control inside the tile that explains itself, such as the box for a shortcut.</summary>
    private static bool HasOwnToolTip(DependencyObject? element, FrameworkElement tile)
    {
        while (element is not null && !ReferenceEquals(element, tile))
        {
            if (element is FrameworkElement { ToolTip: not null })
            {
                return true;
            }

            element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
        }

        return false;
    }
}
