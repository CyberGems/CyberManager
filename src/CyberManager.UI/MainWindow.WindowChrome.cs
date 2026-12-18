using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Interop;
using System.Windows.Threading;
using CyberManager.Common.I18n;
using CyberManager.Common.Models;
using CyberManager.Common.Settings;
using CyberManager.Core.Engine;
using CyberManager.UI.Controls;
using CyberManager.UI.Dialogs;
using CyberManager.UI.Services;
using CyberManager.UI.ViewModels;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Key = System.Windows.Input.Key;
using ModifierKeys = System.Windows.Input.ModifierKeys;

namespace CyberManager.UI;

// Title bar drag interaction and the maximize button icon state.
public partial class MainWindow
{
    private bool _dpiBoundsUpdatePending;

    private void MainWindow_DpiChanged(object sender, DpiChangedEventArgs e)
    {
        if (!_isLoaded || _dpiBoundsUpdatePending) return;
        _dpiBoundsUpdatePending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            _dpiBoundsUpdatePending = false;
            if (!IsLoaded) return;
            // A higher-DPI display can have less room in DIPs. Refit after WPF
            // adopts the new scale, preserving the explicit work-area maximize mode.
            if (WorkAreaMaximize.IsFilled(this)) WorkAreaMaximize.Fill(this);
            else KeepWindowInWorkArea();
        }));
    }

    private void OuterBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var source = e.OriginalSource as DependencyObject;
        if (!IsSearchBarSource(source))
        {
            ClearSearchFocus();
        }

        if (!_isCompactMode || e.ChangedButton != MouseButton.Left) return;

        // The compact view owns its whole surface: its title bar decides "click opens About"
        // vs "drag moves the window", and its buttons, search box, grid and footer must keep
        // receiving their own clicks. Starting a drag here (this is a preview handler, so it
        // runs first) would swallow every one of those, so leave anything inside the compact
        // view to the control itself.
        if (IsDescendantOf(source, CompactView))
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            Maximize_Click(this, e);
            e.Handled = true;
            return;
        }

        e.Handled = true;
        DragWindow();
    }

    private bool IsSearchBarSource(DependencyObject? source) =>
        IsDescendantOf(source, FullSearchBar) ||
        (_isCompactMode && CompactView.IsSearchBarSource(source));

    private void ClearSearchFocus()
    {
        if (SearchBox.IsKeyboardFocusWithin || CompactView.IsSearchFocused)
        {
            Keyboard.ClearFocus();
        }
    }

    private static bool IsDescendantOf(DependencyObject? source, DependencyObject ancestor)
    {
        while (source != null)
        {
            if (ReferenceEquals(source, ancestor)) return true;
            source = VisualTreeHelper.GetParent(source);
        }

        return false;
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        var source = e.OriginalSource as DependencyObject;
        if (IsDescendantOf(source, FullBrandingPanel))
        {
            // Defer the decision to the matching mouse-up: a plain click opens About, while a
            // drag moves the window. Opening About here would make the branding undraggable.
            _brandingPressed = true;
            _brandingPressPoint = e.GetPosition(this);
            e.Handled = true;
            // Capture so a quick drag that leaves the title bar still reaches the move handler.
            FullTitleBar.CaptureMouse();
            return;
        }

        _brandingPressed = false;
        if (FindVisualParent<ButtonBase>(source) != null ||
            FindVisualParent<TextBox>(source) != null ||
            FindVisualParent<Border>(source)?.Name == "NavTabBarBorder" ||
            FindVisualParent<Border>(source)?.Name == nameof(StatsBorder))
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            Maximize_Click(this, e);
            e.Handled = true;
            return;
        }

        e.Handled = true;
        DragWindow();
    }

    private void TitleBar_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || !_brandingPressed) return;
        _brandingPressed = false;
        e.Handled = true;
        if (FullTitleBar.IsMouseCaptured) FullTitleBar.ReleaseMouseCapture();

        // A press that released without moving is a click; anything else was a drag attempt.
        var delta = e.GetPosition(this) - _brandingPressPoint;
        if (Math.Abs(delta.X) < BrandingClickThreshold && Math.Abs(delta.Y) < BrandingClickThreshold)
        {
            ToggleAboutFromBranding();
        }
    }

    private void TitleBar_LostMouseCapture(object sender, MouseEventArgs e)
    {
        // An interrupted gesture must not leave a stale press that a later mouse-up could read
        // as a click on the branding.
        if (!FullTitleBar.IsMouseCaptured) _brandingPressed = false;
    }

    // Shared by pointer and keyboard activation of the branding.
    private void ToggleAboutFromBranding() => ShowAboutDialog();

    private void BrandingPanel_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Space)) return;
        ToggleAboutFromBranding();
        e.Handled = true;
    }

    private void TitleBar_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_brandingPressed || e.LeftButton != MouseButtonState.Pressed) return;

        var delta = e.GetPosition(this) - _brandingPressPoint;
        if (Math.Abs(delta.X) < BrandingClickThreshold && Math.Abs(delta.Y) < BrandingClickThreshold) return;

        // Past the threshold the gesture is a drag: hand it to Windows so the move feels native.
        _brandingPressed = false;
        e.Handled = true;
        if (FullTitleBar.IsMouseCaptured) FullTitleBar.ReleaseMouseCapture();

        // Catch up with the movement made before the native loop starts, so the window stays
        // under the pointer instead of lagging behind by the threshold distance.
        if (WindowState == WindowState.Normal && !WorkAreaMaximize.IsFilled(this))
        {
            Left += delta.X;
            Top += delta.Y;
        }

        DragWindow();
    }

    private void DragWindow()
    {
        var previousCursor = Mouse.OverrideCursor;
        try
        {
            Mouse.OverrideCursor = Cursors.SizeAll;
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero)
            {
                DragMove();
                return;
            }

            // Let Windows perform the native caption drag immediately. This avoids
            // the small WPF DragMove threshold that is noticeable on busy views.
            ReleaseCapture();
            _ = SendMessage(hwnd, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
        }
        finally
        {
            Mouse.OverrideCursor = previousCursor;
        }
    }

    private void UpdateMaximizeButtonIcon()
    {
        if (MaximizeBtn == null || MaximizeIconPath == null) return;

        bool isMaximized = WorkAreaMaximize.IsFilled(this) || WindowState == WindowState.Maximized;
        if (MinimizeBtn != null)
        {
            // With the window maximized Win+Down restores it, so the minimize
            // button no longer advertises that gesture.
            MinimizeBtn.ToolTip = isMaximized
                ? Strings.T("Minimize")
                : HotkeyToolTipContent.WithShortcut(Strings.T("Minimize"), KeyboardShortcuts.Minimize);
        }

        if (isMaximized)
        {
            MaximizeBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("Restore"), KeyboardShortcuts.Restore);
            AutomationProperties.SetName(MaximizeBtn, Strings.T("Restore"));
            MaximizeIconPath.Data = Geometry.Parse(
                "M 6 2 L 6 6 L 2 6 M 6 6 L 2.5 2.5 M 8 12 L 8 8 L 12 8 M 8 8 L 11.5 11.5");
        }
        else
        {
            MaximizeBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("Maximize"), KeyboardShortcuts.Maximize);
            AutomationProperties.SetName(MaximizeBtn, Strings.T("Maximize"));
            MaximizeIconPath.Data = Geometry.Parse(
                "M 3 7 L 3 3 L 7 3 M 3 3 L 6.5 6.5 M 11 7 L 11 11 L 7 11 M 11 11 L 7.5 7.5");
        }
    }
}
