using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CyberManager.UI.Services;

/// <summary>
/// The dimmed backdrop the dialogs float on, like the modal veils in the other
/// suite apps: the owner window goes dark behind the dialog instead of competing
/// with it at full contrast. The veil is a borderless owned window over the owner
/// with a translucent dim, shown just before the modal dialog and closed when it
/// closes. It is deliberately dim-only, with no DWM acrylic: blurring the whole
/// owner window forced a full-area DWM blur pass whose first frame stalled the
/// dialog by a visible beat, while a plain translucent layer composites for free.
/// </summary>
public static class ModalBackdrop
{
    /// <summary>Shows the dialog over its backdrop; returns the dialog result.</summary>
    public static bool? ShowModal(Window dialog, bool dismissOnOutsideClick = false)
    {
        var backdrop = dialog.Owner is { IsVisible: true, WindowState: not WindowState.Minimized } owner
            ? CreateBackdrop(owner)
            : null;

        try
        {
            backdrop?.Show();
            var surfaces = new List<Window>();
            if (dialog.Owner is { } modalOwner) surfaces.Add(modalOwner);
            if (backdrop is not null) surfaces.Add(backdrop);
            using var outsideClick = new ModalOutsideClick(dialog,
                dismissOnOutsideClick ? (Action)dialog.Close : () => ModalAttentionHelper.Trigger(dialog),
                suppressBeep: dismissOnOutsideClick, surfaces.ToArray());
            return dialog.ShowDialog();
        }
        finally
        {
            backdrop?.Close();
        }
    }

    internal static Window CreateBackdrop(Window owner)
    {
        var bounds = owner.WindowState == WindowState.Maximized
            ? new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight)
            : new Rect(owner.Left, owner.Top, owner.Width, owner.Height);

        // Without blur the dim itself carries the veil, so it sits a step deeper
        // than the old acrylic version did. Dark faces take more of it than the
        // light face, whose paper is already pale.
        var dimAlpha = ThemeManager.IsDarkTheme ? 0.52 : 0.36;
        var backdrop = new Window
        {
            Owner = owner,
            Left = bounds.Left,
            Top = bounds.Top,
            Width = bounds.Width,
            Height = bounds.Height,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ShowActivated = false,
            ShowInTaskbar = false,
            Topmost = false,
            IsHitTestVisible = false,
            Content = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb((byte)Math.Round(dimAlpha * 255), 0, 0, 0)),
                IsHitTestVisible = false
            }
        };
        return backdrop;
    }
}
