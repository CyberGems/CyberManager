using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Effects;
using CyberManager.UI.Dialogs;
using CyberManager.UI.Services;

namespace CyberManager.UI;

public partial class MainWindow
{
    private AboutWindow? _aboutWindow;

    private void ShowAboutDialog(bool checkUpdatesNow = false)
    {
        if (_aboutWindow is not null)
        {
            if (checkUpdatesNow) _aboutWindow.AboutContent.CheckUpdatesNow();
            _aboutWindow.Activate();
            return;
        }

        var focus = Keyboard.FocusedElement;
        var area = WorkAreaMaximize.GetWorkAreaDip(this);
        var dialog = new AboutWindow
        {
            Owner = this,
            Width = Math.Min(560, Math.Max(1, area.Width - 32)),
            MaxHeight = Math.Max(1, area.Height - 32)
        };
        dialog.Activated += (_, _) => _updateNotice?.EnsureAboveAbout();
        dialog.Loaded += (_, _) =>
        {
            dialog.Left = Math.Clamp(dialog.Left, area.Left + 16, area.Right - dialog.ActualWidth - 16);
            dialog.Top = Math.Clamp(dialog.Top, area.Top + 16, area.Bottom - dialog.ActualHeight - 16);
            _updateNotice?.EnsureAboveAbout();
        };
        // "Check for updates" opens About and runs the check in place, like CyberWall:
        // the result shows in About's inline status and an available update raises its notice.
        if (checkUpdatesNow) dialog.Loaded += (_, _) => dialog.AboutContent.CheckUpdatesNow();
        var surface = (UIElement)Content;
        var effect = surface.Effect;
        var opacity = surface.Opacity;
        _aboutWindow = dialog;
        try
        {
            surface.SetCurrentValue(UIElement.EffectProperty, new BlurEffect { Radius = 4 });
            surface.SetCurrentValue(UIElement.OpacityProperty, 0.55);
            using var outsideClick = new ModalOutsideClick(dialog, dialog.Close, suppressBeep: true, this);
            dialog.ShowDialog();
        }
        finally
        {
            surface.SetCurrentValue(UIElement.EffectProperty, effect);
            surface.SetCurrentValue(UIElement.OpacityProperty, opacity);
            _aboutWindow = null;
            if (focus is not null) Keyboard.Focus(focus);
        }
    }
}
