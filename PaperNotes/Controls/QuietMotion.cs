using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace PaperNotes.Controls;

/// <summary>
/// The Fukasawa register: things settle, nothing bounces. One easing curve
/// (the web prototype's cubic-bezier(.22,.61,.36,1)), two moves, and a
/// system-level reduced-motion bypass.
/// </summary>
public static class QuietMotion
{
    private static bool? _animationsEnabled;

    public static bool AnimationsEnabled
    {
        get
        {
            if (_animationsEnabled is null)
            {
                try
                {
                    _animationsEnabled = new Windows.UI.ViewManagement.UISettings().AnimationsEnabled;
                }
                catch (Exception)
                {
                    _animationsEnabled = true; // no signal: keep the quiet default
                }
            }

            return _animationsEnabled.Value;
        }
    }

    /// <summary>Rise-and-fade entrance: translate up from <paramref name="riseFrom"/> px while fading in.</summary>
    public static void PlayEntrance(UIElement element, double riseFrom, TimeSpan duration)
        => PlayEnterFrom(element, 0, riseFrom, duration);

    /// <summary>
    /// Sheet swap: the current sheet slides out and fades, the content swaps
    /// while invisible, and the next sheet settles in from the opposite side.
    /// Reduced motion swaps instantly.
    /// </summary>
    public static void PlaySheetSwap(
        UIElement element,
        double exitDx, double exitDy,
        double enterDx, double enterDy,
        Action swapContent)
    {
        if (!AnimationsEnabled)
        {
            swapContent();
            return;
        }

        var transform = new TranslateTransform();
        element.RenderTransform = transform;

        var exit = BuildStoryboard(element, transform,
            toX: exitDx, toY: exitDy, toOpacity: 0, TimeSpan.FromMilliseconds(200));
        exit.Completed += (_, _) =>
        {
            swapContent();
            PlayEnterFrom(element, enterDx, enterDy, TimeSpan.FromMilliseconds(350));
        };
        exit.Begin();
    }

    /// <summary>Glides a translate transform to a target Y on the house curve; fires <paramref name="completed"/> at rest.</summary>
    public static void Glide(UIElement element, TranslateTransform transform, double toY, TimeSpan duration, Action? completed = null)
    {
        if (!AnimationsEnabled)
        {
            transform.Y = toY;
            completed?.Invoke();
            return;
        }

        var storyboard = BuildStoryboard(element, transform, transform.X, toY, element.Opacity, duration);
        if (completed is not null)
        {
            storyboard.Completed += (_, _) => completed();
        }

        storyboard.Begin();
    }

    private static void PlayEnterFrom(UIElement element, double fromX, double fromY, TimeSpan duration)
    {
        if (!AnimationsEnabled)
        {
            return;
        }

        var transform = new TranslateTransform { X = fromX, Y = fromY };
        element.RenderTransform = transform;
        element.Opacity = 0;

        BuildStoryboard(element, transform, toX: 0, toY: 0, toOpacity: 1, duration).Begin();
    }

    private static Storyboard BuildStoryboard(
        UIElement element, TranslateTransform transform,
        double toX, double toY, double toOpacity, TimeSpan duration)
    {
        var storyboard = new Storyboard();

        void Add(DependencyObject target, string property, double to)
        {
            var animation = new DoubleAnimationUsingKeyFrames();
            animation.KeyFrames.Add(new SplineDoubleKeyFrame
            {
                KeyTime = duration,
                Value = to,
                KeySpline = new KeySpline { ControlPoint1 = new(0.22, 0.61), ControlPoint2 = new(0.36, 1.0) },
            });
            Storyboard.SetTarget(animation, target);
            Storyboard.SetTargetProperty(animation, property);
            storyboard.Children.Add(animation);
        }

        Add(transform, "X", toX);
        Add(transform, "Y", toY);
        Add(element, "Opacity", toOpacity);
        return storyboard;
    }
}
