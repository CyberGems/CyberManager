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

// Tray and hotkey management, onboarding replay, application exit, and the window state,
// visibility and title-bar button handlers. Region moved verbatim from the main file.
public partial class MainWindow
{
    #region Tray & Hotkey Management

    private void ToggleWindowVisibility()
    {
        if (IsVisible && WindowState != WindowState.Minimized && IsActive)
        {
            if (App.Settings.MinimizeToTrayOnMinimize)
            {
                Hide();
            }
            else
            {
                WindowState = WindowState.Minimized;
            }
        }
        else
        {
            Show();
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }
            Activate();
            Focus();
            FocusSearchBox(requestHistory: false);
        }
    }

    private void ToggleTrayVisibility()
    {
        if (IsVisible && WindowState != WindowState.Minimized)
        {
            Hide();
            return;
        }

        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }
        Activate();
        Focus();
        FocusSearchBox(requestHistory: false);
    }

    private void OnGlobalHotkeyPressed(int id)
    {
        if (id == GlobalHotkeyService.WidgetHotkeyId)
        {
            ToggleMetricsWidget();
            return;
        }

        ToggleWindowVisibility();
    }

    /// <summary>
    /// Brings the main window back from the tray, restoring it when it was minimized. Shared by
    /// every entry point that has to surface the window (tray menu and floating widget) so they
    /// all behave the same.
    /// </summary>
    private void ShowFromTray()
    {
        if (!IsVisible)
        {
            Show();
        }

        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;

        Activate();
    }

    private void OpenSystemInfoFromTray()
    {
        ShowFromTray();
        NavigateToTab(MainTab.Performance);
    }

    private void OpenSettingsFromTray()
    {
        ShowFromTray();
        NavigateToTab(MainTab.Settings);
    }

    private void OpenAboutFromTray()
    {
        ShowFromTray();
        NavigateToTab(MainTab.About);
    }

    private void SyncUiFromSettings()
    {
        ApplySortingAndFilter();
        if (!string.Equals(_pendingSearch, App.Settings.SearchText, StringComparison.Ordinal))
        {
            SyncSearchFromSettings();
        }
        ApplyTheme();
        ApplyLanguage();
        if (_isCompactMode != App.Settings.CompactMode)
        {
            ApplyViewMode(App.Settings.CompactMode, restoreBounds: false);
        }
        _timer.Interval = TimeSpan.FromMilliseconds(App.Settings.RefreshIntervalMs);
        ApplyModePinState();
        SetHeavyFilterControls(App.Settings.HeavyProcessesOnly);
        SyncCategoryFilterRadio();
        UpdateCategoryChips();
        GroupToggleCheck.IsChecked = App.Settings.GroupProcesses;
        SystemFilterCheck.IsChecked = App.Settings.HideSystemProcesses;
        FontSizeSlider.Value = App.Settings.RowFontSize;
        ProcGrid.FontSize = App.Settings.RowFontSize;
        CompactView.RowFontSize = Math.Min(App.Settings.RowFontSize, 13);
        FontSizeLabel.Text = $"{App.Settings.RowFontSize:F0}px";
    }

    private void ShowOnboarding(bool isReplay)
    {
        if (_isClosed || _isOnboardingOpen) return;
        _isOnboardingOpen = true;
        try
        {
            if (WindowState == WindowState.Minimized)
                WindowState = WindowState.Normal;
            if (!IsVisible)
                Show();
            Activate();

            var wasFirstRun = !App.Settings.OnboardingCompleted;
            var dialog = new Dialogs.OnboardingWindow(
                isReplay,
                onLiveSettingsChanged: () =>
                {
                    SyncUiFromSettings();
                    SettingsTabContent?.LoadCurrentSettings();
                })
            {
                Owner = this
            };

            ModalBackdrop.ShowModal(dialog);

            if ((wasFirstRun || !isReplay) && !App.Settings.OnboardingCompleted)
            {
                App.Settings.OnboardingCompleted = true;
                App.Settings.Save();
            }

            SyncUiFromSettings();
            SettingsTabContent?.LoadCurrentSettings();

            if (wasFirstRun && !isReplay && !App.Settings.HasSeenTrayPinTip)
            {
                ScheduleTrayPinTip(1.5);
            }
        }
        finally
        {
            _isOnboardingOpen = false;
        }
    }

    private void ScheduleTrayPinTip(double delaySeconds = 1.8)
    {
        _trayPinTipTimer?.Stop();
        _trayPinTipTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(delaySeconds) };
        _trayPinTipTimer.Tick += (_, _) =>
        {
            _trayPinTipTimer?.Stop();
            _trayPinTipTimer = null;
            if (!_isClosed && App.Settings.OnboardingCompleted && !App.Settings.HasSeenTrayPinTip)
            {
                ShowTrayPinTip(automatic: true);
            }
        };
        _trayPinTipTimer.Start();
    }

    private void ShowTrayPinTip(bool automatic)
    {
        if (_isClosed) return;
        _trayPinTipTimer?.Stop();
        _trayPinTipTimer = null;
        if (_trayPinTipWindow != null)
        {
            _trayPinTipWindow.Close();
            _trayPinTipWindow = null;
        }
        var win = new Dialogs.TrayPinTipWindow(automatic, markSeen =>
        {
            if (markSeen && !App.Settings.HasSeenTrayPinTip)
            {
                App.Settings.HasSeenTrayPinTip = true;
                App.Settings.Save();
            }
        });
        win.Closed += (_, _) =>
        {
            if (ReferenceEquals(_trayPinTipWindow, win))
            {
                _trayPinTipWindow = null;
            }
        };
        _trayPinTipWindow = win;
        win.Present();
    }

    private void ExitApplication()
    {
        _isExplicitExit = true;
        _trayPinTipTimer?.Stop();
        _trayPinTipWindow?.Close();
        _hotkeyService.Dispose();
        _trayService.Dispose();
        Close();
        Application.Current.Shutdown();
    }

    private void MainWindow_StateChanged(object? sender, EventArgs e) => RestoreMinimizeToolTipIfSafe();

    private void MainWindow_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            RestoreMinimizeToolTipIfSafe();
        }
    }

    /// <summary>
    /// Minimizing while the pointer is over the button can leave WPF's popup tooltip alive
    /// across the hide/minimize cycle. Suppress that tooltip until the pointer leaves the button
    /// after the window is visible again, then restore its original content.
    /// </summary>
    private void SuppressMinimizeToolTipUntilPointerLeaves(object? sender)
    {
        if (sender is not FrameworkElement target || _suppressedMinimizeToolTipTarget is not null)
        {
            return;
        }

        var content = ToolTipService.GetToolTip(target);
        if (content is null)
        {
            return;
        }

        _suppressedMinimizeToolTipTarget = target;
        _suppressedMinimizeToolTipContent = content;
        ToolTipService.SetIsEnabled(target, false);
        ToolTipService.SetToolTip(target, null);
        target.MouseLeave += MinimizeToolTipTarget_MouseLeave;
    }

    private void MinimizeToolTipTarget_MouseLeave(object sender, MouseEventArgs e) => RestoreMinimizeToolTipIfSafe();

    private void RestoreMinimizeToolTipIfSafe()
    {
        var target = _suppressedMinimizeToolTipTarget;
        if (target is null || !IsVisible || WindowState == WindowState.Minimized ||
            (target.IsVisible && target.IsMouseOver))
        {
            return;
        }

        target.MouseLeave -= MinimizeToolTipTarget_MouseLeave;
        ToolTipService.SetToolTip(target, _suppressedMinimizeToolTipContent);
        ToolTipService.SetIsEnabled(target, true);
        _suppressedMinimizeToolTipTarget = null;
        _suppressedMinimizeToolTipContent = null;
    }

    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        SuppressMinimizeToolTipUntilPointerLeaves(sender);

        if (App.Settings.MinimizeToTrayOnMinimize)
        {
            Hide();
        }
        else
        {
            WindowState = WindowState.Minimized;
        }
    }

    private void Maximize_Click(object sender, RoutedEventArgs e)
    {
        if (!WorkAreaMaximize.IsFilled(this) && WindowState == WindowState.Normal) SaveCurrentWindowBounds();
        WorkAreaMaximize.Toggle(this);
        SaveCurrentWindowBounds();
        ThrottledSaveSettings();
        UpdateMaximizeButtonIcon();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        // Route through the same path as the window X so both trigger the close dialog.
        RequestCloseFromUser();
    }

    #endregion
}
