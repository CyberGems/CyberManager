using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace CyberManager.UI.Controls;

/// <summary>
/// Loops a 5.2-second illustration showing how to drag CyberManager out of the Windows tray
/// overflow flyout onto the visible taskbar, with a static fallback when animations are disabled.
/// </summary>
public partial class TrayPinAnimationControl : UserControl
{
    private Storyboard? _storyboard;

    public TrayPinAnimationControl()
    {
        InitializeComponent();
        Loaded += (_, _) => StartOrApplyStatic();
        Unloaded += (_, _) => Stop();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible && IsLoaded) StartOrApplyStatic();
            else if (!IsVisible) Stop();
        };
    }

    private void StartOrApplyStatic()
    {
        Stop();
        if (!SystemParameters.ClientAreaAnimation)
        {
            OverflowFlyout.Opacity = 0.72;
            FlyoutScale.ScaleX = 1;
            FlyoutScale.ScaleY = 1;
            FlyoutTranslate.Y = 0;
            SlotHighlight.Opacity = 1;
            MovingIcon.Opacity = 1;
            IconTranslate.X = 143;
            IconTranslate.Y = 85;
            IconScale.ScaleX = 1;
            IconScale.ScaleY = 1;
            PinnedCheckBadge.Opacity = 1;
            CheckScale.ScaleX = 1;
            CheckScale.ScaleY = 1;
            CursorLayer.Opacity = 0;
            ClickRing.Opacity = 0;
            return;
        }

        _storyboard = BuildStoryboard();
        _storyboard.Begin(this, true);
    }

    private void Stop()
    {
        if (_storyboard == null) return;
        _storyboard.Stop(this);
        _storyboard = null;
    }

    private Storyboard BuildStoryboard()
    {
        var dur = TimeSpan.FromSeconds(5.2);
        var sb = new Storyboard { Duration = dur, RepeatBehavior = RepeatBehavior.Forever };

        static KeyTime Kt(double pct) => KeyTime.FromTimeSpan(TimeSpan.FromSeconds(5.2 * pct));
        static LinearDoubleKeyFrame Lf(double pct, double v) => new(v, Kt(pct));
        static SplineDoubleKeyFrame Sf(double pct, double v) =>
            new(v, Kt(pct), new KeySpline(0.22, 1.0, 0.36, 1.0));

        void AddDouble(DependencyObject target, PropertyPath prop, params DoubleKeyFrame[] frames)
        {
            var anim = new DoubleAnimationUsingKeyFrames { Duration = dur };
            foreach (var f in frames) anim.KeyFrames.Add(f);
            Storyboard.SetTarget(anim, target);
            Storyboard.SetTargetProperty(anim, prop);
            sb.Children.Add(anim);
        }

        // Flyout opacity & lift
        AddDouble(OverflowFlyout, new PropertyPath(OpacityProperty),
            Lf(0.00, 0), Lf(0.10, 0), Lf(0.16, 1), Lf(0.62, 1), Lf(0.70, 0), Lf(1.00, 0));
        AddDouble(FlyoutTranslate, new PropertyPath(System.Windows.Media.TranslateTransform.YProperty),
            Lf(0.00, 6), Lf(0.10, 6), Lf(0.16, 0), Lf(0.62, 0), Lf(0.70, 5), Lf(1.00, 5));
        AddDouble(FlyoutScale, new PropertyPath(System.Windows.Media.ScaleTransform.ScaleXProperty),
            Lf(0.00, 0.94), Lf(0.10, 0.94), Lf(0.16, 1), Lf(0.62, 1), Lf(0.70, 0.95), Lf(1.00, 0.95));
        AddDouble(FlyoutScale, new PropertyPath(System.Windows.Media.ScaleTransform.ScaleYProperty),
            Lf(0.00, 0.94), Lf(0.10, 0.94), Lf(0.16, 1), Lf(0.62, 1), Lf(0.70, 0.95), Lf(1.00, 0.95));

        // Chevron glow during click
        AddDouble(TaskbarChevronGlow, new PropertyPath(OpacityProperty),
            Lf(0.00, 0), Lf(0.06, 0), Lf(0.10, 1), Lf(0.16, 1), Lf(0.21, 0), Lf(1.00, 0));

        // Target taskbar slot highlight
        AddDouble(SlotHighlight, new PropertyPath(OpacityProperty),
            Lf(0.00, 0), Lf(0.34, 0), Lf(0.40, 1), Lf(0.58, 1), Lf(0.65, 0.65), Lf(0.92, 0.65), Lf(0.97, 0), Lf(1.00, 0));

        // Checkmark badge
        AddDouble(PinnedCheckBadge, new PropertyPath(OpacityProperty),
            Lf(0.00, 0), Lf(0.57, 0), Lf(0.64, 1), Lf(0.89, 1), Lf(0.95, 0), Lf(1.00, 0));
        AddDouble(CheckScale, new PropertyPath(System.Windows.Media.ScaleTransform.ScaleXProperty),
            Lf(0.00, 0.5), Lf(0.57, 0.5), Lf(0.64, 1), Lf(0.89, 1), Lf(0.95, 0.5), Lf(1.00, 0.5));
        AddDouble(CheckScale, new PropertyPath(System.Windows.Media.ScaleTransform.ScaleYProperty),
            Lf(0.00, 0.5), Lf(0.57, 0.5), Lf(0.64, 1), Lf(0.89, 1), Lf(0.95, 0.5), Lf(1.00, 0.5));

        // Moving CyberManager icon
        AddDouble(MovingIcon, new PropertyPath(OpacityProperty),
            Lf(0.00, 0), Lf(0.13, 0), Lf(0.18, 1), Lf(0.90, 1), Lf(0.95, 0), Lf(1.00, 0));
        AddDouble(IconTranslate, new PropertyPath(System.Windows.Media.TranslateTransform.XProperty),
            Sf(0.00, 66), Sf(0.27, 66), Sf(0.33, 66), Sf(0.57, 143), Sf(1.00, 143));
        AddDouble(IconTranslate, new PropertyPath(System.Windows.Media.TranslateTransform.YProperty),
            Sf(0.00, 19), Sf(0.27, 19), Sf(0.33, 17), Sf(0.57, 85), Sf(1.00, 85));
        AddDouble(IconScale, new PropertyPath(System.Windows.Media.ScaleTransform.ScaleXProperty),
            Lf(0.00, 0.85), Lf(0.13, 0.85), Lf(0.18, 1), Lf(0.27, 1), Lf(0.33, 1.12), Lf(0.57, 1.08), Lf(0.62, 1), Lf(0.90, 1), Lf(0.95, 0.85), Lf(1.00, 0.85));
        AddDouble(IconScale, new PropertyPath(System.Windows.Media.ScaleTransform.ScaleYProperty),
            Lf(0.00, 0.85), Lf(0.13, 0.85), Lf(0.18, 1), Lf(0.27, 1), Lf(0.33, 1.12), Lf(0.57, 1.08), Lf(0.62, 1), Lf(0.90, 1), Lf(0.95, 0.85), Lf(1.00, 0.85));

        // Pointer cursor
        AddDouble(CursorLayer, new PropertyPath(OpacityProperty),
            Lf(0.00, 0), Lf(0.06, 1), Lf(0.82, 1), Lf(0.92, 0), Lf(1.00, 0));
        AddDouble(CursorTranslate, new PropertyPath(System.Windows.Media.TranslateTransform.XProperty),
            Sf(0.00, 118), Sf(0.06, 78), Sf(0.11, 78), Sf(0.19, 74), Sf(0.29, 74), Sf(0.33, 74), Sf(0.57, 152), Sf(0.62, 156), Sf(0.92, 160), Lf(1.00, 160));
        AddDouble(CursorTranslate, new PropertyPath(System.Windows.Media.TranslateTransform.YProperty),
            Sf(0.00, 58), Sf(0.06, 93), Sf(0.11, 95), Sf(0.19, 27), Sf(0.29, 27), Sf(0.33, 29), Sf(0.57, 93), Sf(0.62, 90), Sf(0.92, 90), Lf(1.00, 90));
        AddDouble(CursorScale, new PropertyPath(System.Windows.Media.ScaleTransform.ScaleXProperty),
            Lf(0.00, 1), Lf(0.11, 0.92), Lf(0.19, 1), Lf(0.33, 0.92), Lf(0.57, 0.92), Lf(0.62, 1), Lf(1.00, 1));
        AddDouble(CursorScale, new PropertyPath(System.Windows.Media.ScaleTransform.ScaleYProperty),
            Lf(0.00, 1), Lf(0.11, 0.92), Lf(0.19, 1), Lf(0.33, 0.92), Lf(0.57, 0.92), Lf(0.62, 1), Lf(1.00, 1));

        // Click ring
        AddDouble(ClickRing, new PropertyPath(OpacityProperty),
            Lf(0.00, 0), Lf(0.08, 0), Lf(0.10, 0.9), Lf(0.15, 0), Lf(0.56, 0), Lf(0.58, 0.9), Lf(0.63, 0), Lf(1.00, 0));
        AddDouble(RingScale, new PropertyPath(System.Windows.Media.ScaleTransform.ScaleXProperty),
            Lf(0.00, 0.4), Lf(0.08, 0.4), Lf(0.10, 0.55), Lf(0.15, 1.5), Lf(0.56, 0.4), Lf(0.58, 0.55), Lf(0.63, 1.5), Lf(1.00, 0.4));
        AddDouble(RingScale, new PropertyPath(System.Windows.Media.ScaleTransform.ScaleYProperty),
            Lf(0.00, 0.4), Lf(0.08, 0.4), Lf(0.10, 0.55), Lf(0.15, 1.5), Lf(0.56, 0.4), Lf(0.58, 0.55), Lf(0.63, 1.5), Lf(1.00, 0.4));

        return sb;
    }
}
