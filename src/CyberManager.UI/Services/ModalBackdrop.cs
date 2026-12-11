using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace CyberManager.UI.Services;

/// <summary>
/// The dimmed, blurred backdrop the dialogs float on, like the modal veils in the
/// other suite apps: the owner window goes soft and dark behind the dialog instead
/// of competing with it at full contrast. The veil is a borderless owned window
/// over the owner with a translucent dim and the same DWM acrylic the menus use,
/// shown just before the modal dialog and closed when it closes.
/// </summary>
public static class ModalBackdrop
{
    /// <summary>Shows the dialog over its backdrop; returns the dialog result.</summary>
    public static bool? ShowModal(Window dialog)
    {
        var backdrop = dialog.Owner is { IsVisible: true, WindowState: not WindowState.Minimized } owner
            ? CreateBackdrop(owner)
            : null;

        try
        {
            backdrop?.Show();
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

        // Dark faces take a deeper dim than the light face, whose paper is already pale.
        var dimAlpha = ThemeManager.IsDarkTheme ? 0.42 : 0.32;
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
        backdrop.SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(backdrop).Handle;
            MenuGlassEffect.ApplyBlur(hwnd, ThemeManager.IsDarkTheme);
        };
        return backdrop;
    }
}
