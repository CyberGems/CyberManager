using System.Windows;
using System.Windows.Media.Animation;

namespace CyberManager.UI.Controls;

/// <summary>
/// Short fade for a panel that just appeared after a layout switch, so the change confirms
/// itself even when the pointer hides the size difference. Only the swapped panel animates;
/// the surrounding card never goes translucent, which would read as a flicker.
/// </summary>
internal static class LayoutChangeFlash
{
    /// <summary>Opacity the fade starts from. Low enough to notice, high enough to read.</summary>
    internal const double StartOpacity = 0.25;

    /// <summary>How long the fade takes. Short enough not to delay the next click.</summary>
    internal static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(220);

    /// <summary>
    /// Fades <paramref name="target"/> in. With animations disabled the panel is simply made
    /// fully opaque, because a user who turned motion off still expects the layout to be there.
    /// </summary>
    internal static void Play(FrameworkElement target, bool animationsEnabled)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (!animationsEnabled)
        {
            target.Opacity = 1;
            return;
        }

        target.BeginAnimation(UIElement.OpacityProperty, CreateFade());
    }

    /// <summary>The fade itself, exposed so its endpoints can be asserted without a window.</summary>
    internal static DoubleAnimation CreateFade() => new()
    {
        From = StartOpacity,
        To = 1,
        Duration = new Duration(Duration),
        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
    };
}
