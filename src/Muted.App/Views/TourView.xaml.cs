using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Muted.App.Controls;
using Muted.App.ViewModels;

using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace Muted.App.Views;

/// <summary>Lights up what a card of the tour is about, and puts the card next to it.</summary>
public partial class TourView : System.Windows.Controls.UserControl
{
    private const double Edge = 16;
    private const double Gap = 12;
    private const double Around = 8;
    private const double SmallestHole = 48;

    private MainWindow? _window;
    private TourViewModel? _tour;
    private bool _placing;

    public TourView()
    {
        InitializeComponent();
        LayoutUpdated += (_, _) => Follow();
        IsVisibleChanged += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, FocusNext);
    }

    /// <summary>What is lit now, in the window; empty for a card about nothing in particular.</summary>
    internal Rect Target { get; private set; }

    internal Rect CardBounds => new(Card.TranslatePoint(new Point(), this), Card.RenderSize);

    /// <summary>Ends the glide at once, for a picture.</summary>
    internal void ShowNow() => Light.BeginAnimation(Spotlight.HoleProperty, null);

    internal void Attach(MainWindow window, TourViewModel tour)
    {
        _window = window;
        _tour = tour;
        DataContext = tour;
        Cover.Margin = new Thickness(0, window.TitleBarHeight, 0, 0);
        tour.Changed += OnTourChanged;
        window.Closed += (_, _) => tour.Changed -= OnTourChanged;
        OnTourChanged(this, EventArgs.Empty);
    }

    private void OnTourChanged(object? sender, EventArgs e)
    {
        var wasOpen = Visibility == Visibility.Visible;
        Visibility = _tour!.IsOpen ? Visibility.Visible : Visibility.Collapsed;
        if (!_tour.IsOpen)
        {
            Target = default;
            return;
        }

        Place(scroll: true, glide: wasOpen);
        FocusNext();
    }

    /// <summary>The page can change under the tour, such as the Stop button that comes with Start.</summary>
    private void Follow()
    {
        if (IsVisible && !_placing)
        {
            Place(scroll: false, glide: false);
        }
    }

    private void Place(bool scroll, bool glide)
    {
        if (_window is null || !IsVisible || ActualHeight <= 0)
        {
            return;
        }

        _placing = true;
        try
        {
            if (scroll)
            {
                _window.UpdateLayout();
            }

            var step = _tour!.Step;
            var target = Find(step.Marks);
            var card = Card.ActualHeight;
            if (scroll && step.Marks.Length > 0 && !target.IsEmpty &&
                _window.ScrollTo(target.Top - Edge, target.Bottom + Around + Gap + card + Edge))
            {
                _window.UpdateLayout();
                target = Find(step.Marks);
            }

            var bar = _window.TitleBarHeight;
            double top;
            if (!target.IsEmpty)
            {
                target.Inflate(Around, Around);
                target.Intersect(new Rect(Edge / 2, 2, ActualWidth - Edge, ActualHeight - 4));
            }

            if (_tour.IsWelcome || target.IsEmpty)
            {
                top = bar + ((ActualHeight - bar - card) / 2);
            }
            else
            {
                if (target.Bottom + Gap + card + Edge <= ActualHeight)
                {
                    top = target.Bottom + Gap;
                }
                else if (target.Top - Gap - card >= bar + Edge)
                {
                    top = target.Top - Gap - card;
                }
                else
                {
                    // Too big for a card next to it: the card stands over the end of it.
                    top = ActualHeight - Edge - card;
                    target.Height = Math.Max(SmallestHole, top - Gap - target.Top);
                }
            }

            top = Math.Round(Math.Max(bar, top));
            if (Math.Abs(Card.Margin.Top - top) > 0.5)
            {
                Card.Margin = new Thickness(24, top, 24, 0);
            }

            MoveLight(target.IsEmpty ? default : target, glide);
        }
        finally
        {
            _placing = false;
        }
    }

    private void MoveLight(Rect target, bool glide)
    {
        if (Near(target, Target))
        {
            return;
        }

        var from = Light.Hole;
        Target = target;
        if (glide && !_tour!.IsMinimal && SystemParameters.ClientAreaAnimation && from.Width > 0 && target.Width > 0)
        {
            Light.Hole = target;
            Light.BeginAnimation(
                Spotlight.HoleProperty,
                new RectAnimation(from, target, TimeSpan.FromMilliseconds(220))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                    FillBehavior = FillBehavior.Stop
                });
        }
        else
        {
            Light.BeginAnimation(Spotlight.HoleProperty, null);
            Light.Hole = target;
        }
    }

    private static bool Near(Rect one, Rect other) =>
        Math.Abs(one.X - other.X) < 0.5 && Math.Abs(one.Y - other.Y) < 0.5 &&
        Math.Abs(one.Width - other.Width) < 0.5 && Math.Abs(one.Height - other.Height) < 0.5;

    /// <summary>Everything from the first name to the last, or the whole page without names.</summary>
    private Rect Find(string[] marks)
    {
        if (marks.Length == 0)
        {
            return _window!.PageContent is { } page ? Bounds(page, page.DesiredSize.Height) : Rect.Empty;
        }

        var found = Rect.Empty;
        foreach (var mark in marks)
        {
            if (_window!.FindMark(mark) is { IsVisible: true } element)
            {
                found.Union(Bounds(element, element.ActualHeight));
            }
        }

        return found;
    }

    private Rect Bounds(FrameworkElement element, double height) =>
        new(element.TranslatePoint(new Point(), this), new Size(element.ActualWidth, Math.Min(height, element.ActualHeight)));

    private void FocusNext()
    {
        if (IsVisible)
        {
            NextButton.Focus();
        }
    }
}
