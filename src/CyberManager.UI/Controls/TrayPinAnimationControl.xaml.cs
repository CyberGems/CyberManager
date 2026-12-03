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
    private readonly Storyboard? _storyboard;

    public TrayPinAnimationControl()
    {
        InitializeComponent();
        _storyboard = Resources["PinAnimationStoryboard"] as Storyboard;
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible && IsLoaded) StartOrApplyStatic();
            else if (!IsVisible) Stop();
        };
    }

    private void UserControl_Loaded(object sender, RoutedEventArgs e) => StartOrApplyStatic();

    private void UserControl_Unloaded(object sender, RoutedEventArgs e) => Stop();

    private void StartOrApplyStatic()
    {
        Stop();
        if (!SystemParameters.ClientAreaAnimation)
        {
            ApplyStaticFallback();
            return;
        }
        _storyboard?.Begin(this, true);
    }

    private void Stop()
    {
        _storyboard?.Stop(this);
    }

    private void ApplyStaticFallback()
    {
        Flyout.Opacity = 1;
        FlyoutScale.ScaleX = 1;
        FlyoutScale.ScaleY = 1;
        FlyoutTranslate.Y = 0;

        SourceGhost.Opacity = 1;
        TaskbarSlot.Width = 26;
        SlotTarget.Opacity = 0.7;

        DragIcon.Opacity = 1;
        DragIconBg.Opacity = 0;
        DragScale.ScaleX = 1;
        DragScale.ScaleY = 1;
        DragTranslate.X = 3;
        DragTranslate.Y = 65;

        CursorPath.Opacity = 0;
        StaticArrow.Visibility = Visibility.Visible;
    }
}
