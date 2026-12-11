using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace CyberManager.UI.Services;

/// <summary>
/// The dimmed, blurred backdrop the dialogs float on, like the modal veils in the
/// other suite apps: the owner window goes soft and dark behind the dialog instead
/// of competing with it at full contrast. The veil is a borderless owned window
/// over the owner with a translucent dim and the same DWM acrylic the menus use,
/// shown just before the modal dialog and closed when it closes.
/// <para>
/// The dialog always wins the race: when window animation is allowed the veil
/// starts transparent and fades in behind the already-visible dialog (the modal
/// loop pumps the fade timer), and the comparatively costly acrylic application
/// is deferred to the first fade tick. Showing the veil fully dressed before the
/// dialog made the modal feel late by a visible beat.
/// </para>
/// </summary>
public static class ModalBackdrop
{
    private static readonly TimeSpan FadeDuration = TimeSpan.FromMilliseconds(150);

    /// <summary>Shows the dialog over its backdrop; returns the dialog result.</summary>
    public static bool? ShowModal(Window dialog)
    {
        var backdrop = dialog.Owner is { IsVisible: true, WindowState: not WindowState.Minimized } owner
            ? CreateBackdrop(owner)
            : null;

        DispatcherTimer? fade = null;
        try
        {
            if (backdrop is not null)
            {
                var animate = SystemParameters.ClientAreaAnimation;
                if (animate) backdrop.Opacity = 0;
                backdrop.Show();
                if (animate)
                {
                    var stopwatch = Stopwatch.StartNew();
                    var blurred = false;
                    fade = new DispatcherTimer(DispatcherPriority.Render)
                    {
                        Interval = TimeSpan.FromMilliseconds(16)
                    };
                    fade.Tick += (_, _) =>
                    {
                        if (!blurred)
                        {
                            blurred = true;
                            ApplyBlur(backdrop);
                        }

                        var progress = stopwatch.Elapsed / FadeDuration;
                        if (progress >= 1)
                        {
                            backdrop.Opacity = 1;
                            fade.Stop();
                        }
                        else
                        {
                            backdrop.Opacity = progress;
                        }
                    };
                    fade.Start();
                }
                else
                {
                    ApplyBlur(backdrop);
                }
            }

            return dialog.ShowDialog();
        }
        finally
        {
            fade?.Stop();
            backdrop?.Close();
        }
    }

    private static void ApplyBlur(Window backdrop)
    {
        var hwnd = new WindowInteropHelper(backdrop).Handle;
        MenuGlassEffect.ApplyBlur(hwnd, ThemeManager.IsDarkTheme);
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
        return backdrop;
    }
}
