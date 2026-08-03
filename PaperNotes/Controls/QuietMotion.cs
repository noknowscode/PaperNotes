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
    {
        if (!AnimationsEnabled)
        {
            return;
        }

        var transform = new TranslateTransform { Y = riseFrom };
        element.RenderTransform = transform;
        element.Opacity = 0;

        var spline = new KeySpline { ControlPoint1 = new(0.22, 0.61), ControlPoint2 = new(0.36, 1.0) };

        var rise = new DoubleAnimationUsingKeyFrames();
        rise.KeyFrames.Add(new SplineDoubleKeyFrame { KeyTime = duration, Value = 0, KeySpline = spline });
        Storyboard.SetTarget(rise, transform);
        Storyboard.SetTargetProperty(rise, "Y");

        var fade = new DoubleAnimationUsingKeyFrames();
        fade.KeyFrames.Add(new SplineDoubleKeyFrame
        {
            KeyTime = duration,
            Value = 1,
            KeySpline = new KeySpline { ControlPoint1 = new(0.22, 0.61), ControlPoint2 = new(0.36, 1.0) },
        });
        Storyboard.SetTarget(fade, element);
        Storyboard.SetTargetProperty(fade, "Opacity");

        var storyboard = new Storyboard();
        storyboard.Children.Add(rise);
        storyboard.Children.Add(fade);
        storyboard.Begin();
    }
}
