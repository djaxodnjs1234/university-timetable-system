using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.System;
using TimetableScheduler.Services;

namespace TimetableScheduler.Tutorial;

/// <summary>One stop of the guided tour: two short lines about one real part of the screen.</summary>
/// <param name="Prepare">Brings the right screen up and returns the element to highlight, or null for none.</param>
/// <param name="Side">Where the card goes first; <see cref="CardSide.Auto"/> tries below, right, left, above.</param>
public sealed record GuidedTourStep(
    string Title, string Body, Func<Task<FrameworkElement?>> Prepare, CardSide Side = CardSide.Auto);

public enum CardSide { Auto, Right }

/// <summary>
/// Web-style product tour drawn over the whole shell: everything but the current target is dimmed, the target
/// gets a rounded highlight box, and a small card next to it explains it. Moving between steps glides the
/// cut-out, box and card together. The overlay takes all pointer input while it is open.
/// </summary>
public sealed partial class GuidedTourOverlay : UserControl
{
    private const double HolePadding = 6;
    private const double CardGap = 14;
    private const double EdgeMargin = 12;
    private const double HoleRadius = 10;
    private static readonly double MoveMilliseconds = 380;

    private IReadOnlyList<GuidedTourStep> _steps = [];
    private TaskCompletionSource<bool>? _finished;
    private FrameworkElement? _target;
    private int _index;
    private bool _busy;

    private Rect _holeFrom, _holeTo, _holeNow;
    private Point _cardFrom, _cardTo, _cardNow;
    private readonly Stopwatch _tweenClock = new();
    private bool _tweening;
    private bool _tracking;

    public GuidedTourOverlay()
    {
        InitializeComponent();
        PreviewKeyDown += Overlay_PreviewKeyDown;
        TourCard.TabFocusNavigation = KeyboardNavigationMode.Cycle;
    }

    public bool IsRunning => _finished is not null;

    /// <summary>Runs the tour; true when the user reached the end, false when it was skipped.</summary>
    public Task<bool> RunAsync(IReadOnlyList<GuidedTourStep> steps)
    {
        if (_finished is not null) return _finished.Task;
        _steps = steps;
        _finished = new TaskCompletionSource<bool>();
        _index = 0;
        Visibility = Visibility.Visible;
        Opacity = 0;
        var size = RootSize();
        _holeNow = new Rect(size.Width / 2, size.Height / 2, 0, 0);
        _cardNow = new Point(Math.Max(EdgeMargin, (size.Width - TourCard.Width) / 2), size.Height / 2);
        Apply(_holeNow, _cardNow);
        BuildProgressDots();
        _tweening = false;
        CompositionTarget.Rendering += CompositionTarget_Rendering;
        Fade(this, 0, 1, 220);
        _ = ShowStepAsync(0);
        return _finished.Task;
    }

    private async Task ShowStepAsync(int index)
    {
        if (_busy || _finished is null) return;
        _busy = true;
        _tracking = false;
        SetButtonsEnabled(false);
        try
        {
            _index = index;
            var step = _steps[index];
            FrameworkElement? target = null;
            try { target = await step.Prepare(); }
            catch (Exception exception) { AppDiagnostics.Record(exception, "사용법 안내 화면 준비 실패"); }

            if (target is not null && (target.ActualWidth < 1 || target.ActualHeight < 1 || target.XamlRoot is null))
                target = null;
            if (target is not null)
            {
                target.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
                await Task.Delay(60);
            }
            _target = target;

            StepCounterText.Text = $"{index + 1} / {_steps.Count}";
            StepTitleText.Text = step.Title;
            StepBodyText.Text = step.Body;
            NextButton.Content = index == _steps.Count - 1 ? "완료" : "다음";
            PreviousButton.Visibility = index > 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateProgressDots();
            Fade(TourCardContent, 0, 1, 200);

            StartTween(ComputeLayout());
            _tracking = true;
        }
        finally
        {
            _busy = false;
            SetButtonsEnabled(true);
            NextButton.Focus(FocusState.Programmatic);
        }
    }

    private (Rect Hole, Point Card) ComputeLayout()
    {
        var size = RootSize();
        var cardSize = MeasureCard();
        if (_target is null)
            return (new Rect(size.Width / 2, size.Height / 2, 0, 0),
                new Point(Clamp((size.Width - cardSize.Width) / 2, size.Width - cardSize.Width),
                    Clamp((size.Height - cardSize.Height) / 2, size.Height - cardSize.Height)));

        Rect bounds;
        try
        {
            bounds = _target.TransformToVisual(TourRoot)
                .TransformBounds(new Rect(0, 0, _target.ActualWidth, _target.ActualHeight));
        }
        catch (ArgumentException)
        {
            return (new Rect(size.Width / 2, size.Height / 2, 0, 0), new Point(EdgeMargin, EdgeMargin));
        }

        var left = Math.Max(2, bounds.X - HolePadding);
        var top = Math.Max(2, bounds.Y - HolePadding);
        var right = Math.Min(size.Width - 2, bounds.Right + HolePadding);
        var bottom = Math.Min(size.Height - 2, bounds.Bottom + HolePadding);
        var hole = new Rect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
        return (hole, PlaceCard(hole, cardSize, size, _steps[_index].Side));
    }

    /// <summary>Below, right, left, above the target; otherwise against the roomiest side.</summary>
    private static Point PlaceCard(Rect hole, Size card, Size root, CardSide side)
    {
        double ClampX(double x) => Math.Min(Math.Max(EdgeMargin, x), Math.Max(EdgeMargin, root.Width - card.Width - EdgeMargin));
        double ClampY(double y) => Math.Min(Math.Max(EdgeMargin, y), Math.Max(EdgeMargin, root.Height - card.Height - EdgeMargin));

        var fitsRight = hole.Right + CardGap + card.Width + EdgeMargin <= root.Width;
        if (side == CardSide.Right && fitsRight)
            return new Point(hole.Right + CardGap, ClampY(hole.Y));
        if (hole.Bottom + CardGap + card.Height + EdgeMargin <= root.Height)
            return new Point(ClampX(hole.X), hole.Bottom + CardGap);
        if (fitsRight)
            return new Point(hole.Right + CardGap, ClampY(hole.Y));
        if (hole.X - CardGap - card.Width >= EdgeMargin)
            return new Point(hole.X - CardGap - card.Width, ClampY(hole.Y));
        if (hole.Y - CardGap - card.Height >= EdgeMargin)
            return new Point(ClampX(hole.X), hole.Y - CardGap - card.Height);

        // Nothing fits fully: lean against the roomiest side so the card covers as little of the target as
        // possible. A target that fills the window gets the card in its bottom-right corner.
        var room = new (double Ratio, Point At)[]
        {
            ((root.Width - hole.Right) / card.Width, new Point(ClampX(hole.Right + CardGap), ClampY(hole.Y))),
            (hole.X / card.Width, new Point(ClampX(hole.X - CardGap - card.Width), ClampY(hole.Y))),
            ((root.Height - hole.Bottom) / card.Height, new Point(ClampX(hole.X), ClampY(hole.Bottom + CardGap))),
            (hole.Y / card.Height, new Point(ClampX(hole.X), ClampY(hole.Y - CardGap - card.Height))),
        }.MaxBy(option => option.Ratio);
        return room.Ratio >= 0.5
            ? room.At
            : new Point(ClampX(hole.Right - card.Width - 20), ClampY(hole.Bottom - card.Height - 20));
    }

    private Size MeasureCard()
    {
        TourCard.Measure(new Size(TourCard.Width, double.PositiveInfinity));
        return new Size(TourCard.Width, TourCard.DesiredSize.Height);
    }

    private Size RootSize() => new(Math.Max(1, TourRoot.ActualWidth), Math.Max(1, TourRoot.ActualHeight));

    private static double Clamp(double value, double max) => Math.Min(Math.Max(EdgeMargin, value), Math.Max(EdgeMargin, max - EdgeMargin));

    private void StartTween((Rect Hole, Point Card) to)
    {
        _holeFrom = _holeNow;
        _cardFrom = _cardNow;
        _holeTo = to.Hole;
        _cardTo = to.Card;
        _tweenClock.Restart();
        _tweening = true;
    }

    /// <summary>
    /// Runs every frame while the tour is open. It follows the target when the page finishes its layout late,
    /// scrolls or resizes, and advances the glide between steps.
    /// </summary>
    private void CompositionTarget_Rendering(object? sender, object e)
    {
        if (_tracking && !_busy)
        {
            var layout = ComputeLayout();
            if (Moved(layout.Hole, _holeTo) || Moved(layout.Card, _cardTo))
            {
                if (_tweening)
                {
                    _holeTo = layout.Hole;
                    _cardTo = layout.Card;
                }
                else
                    StartTween(layout);
            }
        }
        if (!_tweening) return;
        var t = Math.Min(1, _tweenClock.Elapsed.TotalMilliseconds / MoveMilliseconds);
        var eased = 1 - Math.Pow(1 - t, 3);
        _holeNow = new Rect(
            Lerp(_holeFrom.X, _holeTo.X, eased), Lerp(_holeFrom.Y, _holeTo.Y, eased),
            Lerp(_holeFrom.Width, _holeTo.Width, eased), Lerp(_holeFrom.Height, _holeTo.Height, eased));
        _cardNow = new Point(Lerp(_cardFrom.X, _cardTo.X, eased), Lerp(_cardFrom.Y, _cardTo.Y, eased));
        Apply(_holeNow, _cardNow);
        if (t >= 1) _tweening = false;
    }

    private static bool Moved(Rect a, Rect b) =>
        Math.Abs(a.X - b.X) > 0.5 || Math.Abs(a.Y - b.Y) > 0.5
        || Math.Abs(a.Width - b.Width) > 0.5 || Math.Abs(a.Height - b.Height) > 0.5;

    private static bool Moved(Point a, Point b) => Math.Abs(a.X - b.X) > 0.5 || Math.Abs(a.Y - b.Y) > 0.5;

    private static double Lerp(double from, double to, double t) => from + (to - from) * t;

    private void Apply(Rect hole, Point card)
    {
        var size = RootSize();
        DimOuterRect.Rect = new Rect(0, 0, size.Width, size.Height);
        while (DimGeometry.Children.Count > 1) DimGeometry.Children.RemoveAt(1);
        if (hole.Width >= 1 && hole.Height >= 1) DimGeometry.Children.Add(RoundedRect(hole, HoleRadius));

        var hasHole = hole.Width >= 1 && hole.Height >= 1;
        HighlightRing.Visibility = hasHole ? Visibility.Visible : Visibility.Collapsed;
        HighlightGlow.Visibility = HighlightRing.Visibility;
        if (hasHole)
        {
            Place(HighlightRing, hole.X, hole.Y, hole.Width, hole.Height);
            Place(HighlightGlow, hole.X - 4, hole.Y - 4, hole.Width + 8, hole.Height + 8);
        }
        Canvas.SetLeft(TourCard, card.X);
        Canvas.SetTop(TourCard, card.Y);
    }

    private static PathGeometry RoundedRect(Rect r, double radius)
    {
        radius = Math.Min(radius, Math.Min(r.Width, r.Height) / 2);
        var corner = new Size(radius, radius);
        var figure = new PathFigure { StartPoint = new Point(r.X + radius, r.Y), IsClosed = true, IsFilled = true };
        void Line(double x, double y) => figure.Segments.Add(new LineSegment { Point = new Point(x, y) });
        void Arc(double x, double y) => figure.Segments.Add(new ArcSegment
            { Point = new Point(x, y), Size = corner, SweepDirection = SweepDirection.Clockwise });
        Line(r.Right - radius, r.Y);
        Arc(r.Right, r.Y + radius);
        Line(r.Right, r.Bottom - radius);
        Arc(r.Right - radius, r.Bottom);
        Line(r.X + radius, r.Bottom);
        Arc(r.X, r.Bottom - radius);
        Line(r.X, r.Y + radius);
        Arc(r.X + radius, r.Y);
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return geometry;
    }

    private static void Place(FrameworkElement element, double x, double y, double width, double height)
    {
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        element.Width = width;
        element.Height = height;
    }

    private void TourRoot_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        // A window resize snaps instead of gliding; the per-frame tracking keeps it in place afterwards.
        if (_finished is null || _busy || !_tracking) return;
        var layout = ComputeLayout();
        _holeNow = _holeTo = layout.Hole;
        _cardNow = _cardTo = layout.Card;
        _tweening = false;
        Apply(_holeNow, _cardNow);
    }

    private void BuildProgressDots()
    {
        ProgressDots.Children.Clear();
        for (var i = 0; i < _steps.Count; i++)
            ProgressDots.Children.Add(new Ellipse { Width = 6, Height = 6 });
    }

    private void UpdateProgressDots()
    {
        var active = (Brush)Application.Current.Resources["InkBrush"];
        var idle = (Brush)Application.Current.Resources["BorderBrush"];
        for (var i = 0; i < ProgressDots.Children.Count; i++)
        {
            var dot = (Ellipse)ProgressDots.Children[i];
            dot.Fill = i == _index ? active : idle;
            dot.Width = i == _index ? 16 : 6;
        }
    }

    private void SetButtonsEnabled(bool enabled)
    {
        NextButton.IsEnabled = enabled;
        PreviousButton.IsEnabled = enabled;
    }

    private static void Fade(UIElement element, double from, double to, double milliseconds)
    {
        var animation = new DoubleAnimation
        {
            From = from, To = to, Duration = TimeSpan.FromMilliseconds(milliseconds),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        Storyboard.SetTarget(animation, element);
        Storyboard.SetTargetProperty(animation, nameof(Opacity));
        var storyboard = new Storyboard();
        storyboard.Children.Add(animation);
        storyboard.Begin();
    }

    private void NextButton_Click(object sender, RoutedEventArgs e) => GoNext();

    private void PreviousButton_Click(object sender, RoutedEventArgs e) => GoPrevious();

    private void SkipButton_Click(object sender, RoutedEventArgs e) => Finish(completed: false);

    private void GoNext()
    {
        if (_busy) return;
        if (_index >= _steps.Count - 1) Finish(completed: true);
        else _ = ShowStepAsync(_index + 1);
    }

    private void GoPrevious()
    {
        if (_busy || _index == 0) return;
        _ = ShowStepAsync(_index - 1);
    }

    private void Overlay_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Escape: Finish(completed: false); break;
            case VirtualKey.Right: GoNext(); break;
            case VirtualKey.Left: GoPrevious(); break;
            default: return;
        }
        e.Handled = true;
    }

    private void Finish(bool completed)
    {
        var finished = _finished;
        if (finished is null) return;
        _finished = null;
        _target = null;
        _tracking = false;
        _tweening = false;
        CompositionTarget.Rendering -= CompositionTarget_Rendering;
        Visibility = Visibility.Collapsed;
        finished.TrySetResult(completed);
    }
}
