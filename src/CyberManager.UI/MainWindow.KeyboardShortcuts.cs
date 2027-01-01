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

// Keyboard navigation: window-level and process-grid key handling, arrow selection moves
// and the selection-dependent UI sync. Region moved verbatim from the main file.
public partial class MainWindow
{
    #region Keyboard Navigation & Shortcuts

    private bool IsCurrentSearchFocused => _isCompactMode ? CompactView.IsSearchFocused :
        CurrentTab == MainTab.Services ? ServicesTabContent.IsSearchFocused : SearchBox.IsFocused;

    public void FocusSearchBox(bool requestHistory = true)
    {
        if (_isCompactMode)
        {
            CompactView.FocusSearchBox(requestHistory);
        }
        else if (CurrentTab == MainTab.Settings)
        {
            SettingsTabContent.FocusSearch();
        }
        else if (CurrentTab == MainTab.Services)
        {
            ServicesTabContent.FocusSearchBox();
        }
        else
        {
            if (requestHistory) SearchHistoryInput.FocusFromUser(SearchBox);
            else SearchHistoryInput.RestoreFocus(SearchBox);
            SearchBox.SelectAll();
        }
    }

    private bool HandleSearchFocusShortcut()
    {
        if (!_isCompactMode && CurrentTab == MainTab.Settings)
        {
            // A shortcut recorder owns the keyboard, including Ctrl+F and Ctrl+E.
            if (SettingsTabContent.IsCapturingHotkey) return false;
            SettingsTabContent.FocusSearch();
            return true;
        }

        FocusSearchBox();
        return true;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var modifiers = Keyboard.Modifiers;

        // A shortcut recorder owns the whole keyboard while it is capturing: tunneling runs
        // through the window before the focused recorder box sees the key, so every global
        // shortcut would otherwise consume it first.
        if (!_isCompactMode && CurrentTab == MainTab.Settings && SettingsTabContent.IsCapturingHotkey) return;

        if (modifiers == ModifierKeys.Control && key == Key.N)
        {
            e.Handled = true;
            NewTask_Click(this, new RoutedEventArgs());
            return;
        }

        if (modifiers == ModifierKeys.Alt && key == Key.M)
        {
            e.Handled = true;
            _moreMenuKeyboardInvoked = true;
            ToggleMoreMenu(_isCompactMode ? CompactView.MoreButton : MoreBtn);
            return;
        }

        if (modifiers == ModifierKeys.Control && (key == Key.OemQuestion || key == Key.Divide))
        {
            e.Handled = true;
            ShowKeyboardShortcutsDialog();
            return;
        }

        if (modifiers == ModifierKeys.None && key == Key.F1)
        {
            e.Handled = true;
            About_Click(this, new RoutedEventArgs());
            return;
        }

        if (modifiers == ModifierKeys.Alt && key == Key.U)
        {
            e.Handled = true;
            UpdatePill_UpdateRequested(UpdatePill, EventArgs.Empty);
            return;
        }

        if (modifiers == ModifierKeys.Alt && key == Key.P)
        {
            e.Handled = true;
            CompactView_PinRequested(CompactView, new RoutedEventArgs());
            return;
        }

        // Win+Up / Win+Down belong to the shell, but this window paints its own
        // rounded, transparent surface, so Windows leaves those keys to the app.
        // The same actions run here so the gesture is never dead.
        if (modifiers == ModifierKeys.Windows && key == Key.Up)
        {
            e.Handled = true;
            // Win+Up only maximizes; restoring belongs to Win+Down, as in Windows.
            if (!WorkAreaMaximize.IsFilled(this) && WindowState != WindowState.Maximized)
                Maximize_Click(this, new RoutedEventArgs());
            return;
        }

        if (modifiers == ModifierKeys.Windows && key == Key.Down)
        {
            e.Handled = true;
            // Windows restores a maximized window with Win+Down and minimizes a
            // normal one, so the gesture follows the window state.
            if (WorkAreaMaximize.IsFilled(this) || WindowState == WindowState.Maximized)
                Maximize_Click(this, new RoutedEventArgs());
            else
                Minimize_Click(this, new RoutedEventArgs());
            return;
        }

        // Window controls use the Windows gestures (Win+Down / Win+Up), which
        // the shell handles without an application-level binding.
        if (modifiers == ModifierKeys.Alt && key == Key.F4)
        {
            e.Handled = true;
            // Alt+F4 is the close shortcut even when the X is configured to
            // minimize to the tray, so it bypasses the close prompt.
            _isExplicitExit = true;
            Close();
            return;
        }

        if (modifiers == ModifierKeys.Alt && key == Key.C)
        {
            e.Handled = true;
            ApplyViewMode(!_isCompactMode, restoreBounds: false);
            return;
        }

        if (modifiers == ModifierKeys.Alt && key == Key.H)
        {
            if (_isCompactMode || CurrentTab == MainTab.Processes)
            {
                e.Handled = OpenDiskHeaderMenuFromKeyboard();
            }
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control && (e.Key == Key.D1 || e.Key == Key.NumPad1))
        {
            e.Handled = true;
            NavigateToTab(MainTab.Processes);
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control && (e.Key == Key.D2 || e.Key == Key.NumPad2))
        {
            e.Handled = true;
            NavigateToTab(MainTab.Performance);
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control && (e.Key == Key.D4 || e.Key == Key.NumPad4))
        {
            e.Handled = true;
            OpenDiskPerformance();
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control && (e.Key == Key.D3 || e.Key == Key.NumPad3))
        {
            e.Handled = true;
            NavigateToTab(MainTab.Settings);
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control && (e.Key == Key.D5 || e.Key == Key.NumPad5))
        {
            e.Handled = true;
            NavigateToTab(MainTab.Startup);
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F)
        {
            if (!HandleSearchFocusShortcut()) return;
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.E)
        {
            if (!HandleSearchFocusShortcut()) return;
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.G)
        {
            e.Handled = true;
            SetGroupByApp(!App.Settings.GroupProcesses);
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.H)
        {
            e.Handled = true;
            SetSystemFilterControls(!App.Settings.HideSystemProcesses);
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control && (e.Key == Key.OemComma || e.Key == Key.OemPeriod))
        {
            e.Handled = true;
            NavigateToTab(MainTab.Settings);
            return;
        }

        // Refresh is F5 only. Ctrl+R belongs to the process grid, where it restarts the
        // selected process. Consuming it here would shadow that handler, because Preview
        // events tunnel from the window down to the grid before reaching it.
        if (e.Key == Key.F5)
        {
            e.Handled = true;
            if (!_isCompactMode && CurrentTab == MainTab.Services) ServicesTabContent.RefreshNow();
            else _ = RefreshAsync(force: true);
            return;
        }

        if (e.Key == Key.OemQuestion || (e.Key == Key.Divide && Keyboard.Modifiers == ModifierKeys.None))
        {
            if (!IsCurrentSearchFocused)
            {
                e.Handled = true;
                FocusSearchBox();
                return;
            }
        }
    }

    private void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // The history popup is open: Escape dismisses it, Down walks into it.
        if (e.Key == Key.Escape && TryDismissSearchHistoryPopup())
        {
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Down && TryFocusFirstSearchHistoryItem())
        {
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter)
        {
            CommitSearchHistory(SearchBox.Text);
        }

        if (e.Key == Key.Down || e.Key == Key.Enter)
        {
            if (ProcGrid.Items.Count > 0)
            {
                e.Handled = true;
                if (ProcGrid.SelectedIndex < 0) ProcGrid.SelectedIndex = 0;
                ProcGrid.Focus();
                var item = ProcGrid.SelectedItem;
                if (item != null)
                {
                    ProcGrid.ScrollIntoView(item);
                    ProcGrid.UpdateLayout();
                    if (ProcGrid.ItemContainerGenerator.ContainerFromItem(item) is DataGridRow row)
                    {
                        row.Focus();
                    }
                }
            }
            return;
        }

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            if (!string.IsNullOrEmpty(SearchBox.Text))
            {
                SearchBox.Text = "";
            }
            else
            {
                ProcGrid.Focus();
            }
        }
    }

    private void ProcGrid_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var grid = sender as DataGrid ?? ProcGrid;
        if (TryOpenFocusedHeaderMenu(grid, e)) return;
        if (TryNavigateFocusedHeader(grid, e)) return;

        if (e.Key == Key.Up || e.Key == Key.Down)
        {
            // The grid's built-in navigation only moves the current cell (the focus rectangle),
            // leaving the selection behind, so Up/Down would visibly do nothing. Take over the
            // gesture and move the selection itself: plain arrows select a single row, Shift
            // extends the range from the existing anchor.
            if (MoveSelectionByArrow(grid, e.Key == Key.Down ? 1 : -1))
            {
                e.Handled = true;
                return;
            }
        }

        if (e.Key == Key.Right)
        {
            if (Selected is { IsGroupParent: true, IsExpanded: false } p)
            {
                _expandedGroups.Add(p.Name);
                ApplySortingAndFilter();
                e.Handled = true;
                return;
            }
        }
        else if (e.Key == Key.Left)
        {
            if (Selected is { IsGroupParent: true, IsExpanded: true } p)
            {
                _expandedGroups.Remove(p.Name);
                ApplySortingAndFilter();
                e.Handled = true;
                return;
            }
            else if (Selected is { IsGroupChild: true } c)
            {
                var parent = _view.FirstOrDefault(x => x.IsGroupParent && (x.Children.Contains(c) || x.Name.Equals(c.Name, StringComparison.OrdinalIgnoreCase)));
                if (parent != null)
                {
                    SetSelectedProcess(parent);
                    grid.ScrollIntoView(parent);
                }
                e.Handled = true;
                return;
            }
        }
        else if (e.Key == Key.Space || e.Key == Key.Enter)
        {
            if (Selected is { IsGroupParent: true } p)
            {
                if (_expandedGroups.Contains(p.Name)) _expandedGroups.Remove(p.Name);
                else _expandedGroups.Add(p.Name);
                ApplySortingAndFilter();
                e.Handled = true;
                return;
            }
        }
        else if (e.Key == Key.Delete)
        {
            e.Handled = true;
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                KillTree_Click(sender, e);
            }
            else
            {
                Kill_Click(sender, e);
            }
            return;
        }        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.P)
        {
            SetDetectionPaused(!_detectionPaused);
            e.Handled = true;
            return;
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.R)
        {
            // Ctrl+R restarts the selected process. The window-level handler deliberately
            // leaves this gesture alone so it reaches the grid, and refresh stays on F5.
            if (Selected != null)
            {
                Restart_Click(sender, e);
                e.Handled = true;
                return;
            }
        }
        else if (e.Key == Key.Apps || (e.Key == Key.F10 && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)))
        {
            if (Selected is { } selected)
            {
                grid.ScrollIntoView(selected);
                grid.UpdateLayout();
                if (GetRowForItem(grid, selected) is { } row)
                {
                    PrepareContextMenu(row, selected, grid);
                    ProcContextMenu.IsOpen = true;
                    e.Handled = true;
                    return;
                }
            }
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.I)
        {
            // Ctrl+I copies the full process summary; plain Ctrl+C stays on the path.
            if (Selected != null)
            {
                CopyProcessInfoToClipboard(Selected);
                e.Handled = true;
                return;
            }
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.C)
        {
            if (Selected != null)
            {
                CopyPath_Click(sender, e);
                e.Handled = true;
                return;
            }
        }

        // Type-to-Search auto-focus. Shift must be excluded as well as Ctrl/Alt/Win: holding
        // Shift while pressing an arrow key extends the selection, and Shift+A..Z / Shift+digits
        // are selection gestures too, so they must reach the grid untouched.
        if (Keyboard.Modifiers == ModifierKeys.None)
        {
            if ((e.Key >= Key.A && e.Key <= Key.Z) || (e.Key >= Key.D0 && e.Key <= Key.D9) || (e.Key >= Key.NumPad0 && e.Key <= Key.NumPad9))
            {
                FocusSearchBox();
            }
        }
    }

    /// <summary>
    /// Moves focus between visible column headers with Left/Right while a header owns focus.
    /// Runs at grid level because tunneled preview events reach the grid before the header,
    /// and consuming the key here keeps row/group navigation from also reacting to it.
    /// </summary>
    private static bool TryNavigateFocusedHeader(DataGrid grid, KeyEventArgs e)
    {
        if (e.Key is not (Key.Left or Key.Right) || Keyboard.Modifiers != ModifierKeys.None) return false;
        var focused = Keyboard.FocusedElement as DataGridColumnHeader
            ?? FindVisualParent<DataGridColumnHeader>(e.OriginalSource as DependencyObject);
        if (focused?.Column is null || !grid.Columns.Contains(focused.Column)) return false;
        if (!focused.IsKeyboardFocused && !focused.IsKeyboardFocusWithin) return false;
        if (!HeaderContextMenu.TryNavigate(grid, focused, e)) return false;
        e.Handled = true;
        return true;
    }

    /// <summary>
    /// Moves the selection one row up or down, the way a list control is expected to behave.
    /// </summary>
    /// <remarks>
    /// The grid's own navigation moves only the current cell, which is why arrow keys used to
    /// leave the selection untouched. Plain arrows collapse the selection onto the new row; while
    /// Shift is held the range is extended from the anchor that started the run, matching the
    /// usual Shift+Arrow contract. Returns false when there is nothing to move onto (empty grid or
    /// already at the end), so the caller can let the event fall through instead of swallowing it.
    /// </remarks>
    private bool MoveSelectionByArrow(DataGrid grid, int delta)
    {
        var items = grid.Items.OfType<ProcessInfo>().ToList();
        if (items.Count == 0) return false;

        var extending = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

        // Plain arrows move from the row that is selected right now, so the caret follows the
        // selection. A Shift run instead grows from the row it started on, which is why the anchor
        // is only consulted while extending. Rows are matched by process identity because the
        // periodic refresh replaces the item objects and the default CPU sort reorders them.
        var from = grid.SelectedItem as ProcessInfo;
        if (extending && _selectionAnchor is { } identity)
        {
            from = items.FirstOrDefault(item => SameProcessIdentity(item, identity)) ?? from;
        }

        from ??= items[0];

        var fromIndex = items.IndexOf(from);
        if (fromIndex < 0) fromIndex = 0;

        var targetIndex = fromIndex + delta;
        if (targetIndex < 0 || targetIndex >= items.Count) return false;

        var target = items[targetIndex];

        if (!extending)
        {
            // Plain arrow: the new row becomes the whole selection and the fresh anchor.
            _selectionAnchor = new ProcessIdentity(target.Pid, target.StartTime);
            _syncingSelection = true;
            try
            {
                grid.SelectedItems.Clear();
                grid.SelectedItems.Add(target);
                EnsureCurrentCell(grid, target);
            }
            finally
            {
                _syncingSelection = false;
            }

            MirrorSelectionToOther(grid, new[] { target });
            SyncSelectionDependentUi(target, new[] { target });
        }
        else
        {
            // Shift+Arrow: keep the existing range and add or drop the row we just reached. The
            // anchor stays put so the selection grows and shrinks under the moving edge.
            _selectionAnchor ??= new ProcessIdentity(from.Pid, from.StartTime);
            var current = GetMultiSelection(grid);

            _syncingSelection = true;
            try
            {
                if (current.Contains(target))
                {
                    // Walking back onto a row that is already part of the range removes it, so
                    // shrinking the selection does not require releasing Shift.
                    if (current.Count > 1) grid.SelectedItems.Remove(target);
                }
                else
                {
                    grid.SelectedItems.Add(target);
                }

                EnsureCurrentCell(grid, target);
            }
            finally
            {
                _syncingSelection = false;
            }

            var updated = GetMultiSelection(grid);
            var displayOrder = items.Where(updated.Contains).ToList();
            MirrorSelectionToOther(grid, displayOrder);
            SyncSelectionDependentUi(target, displayOrder);
        }

        grid.ScrollIntoView(target);
        return true;
    }

    /// <summary>
    /// Refreshes the controls that depend on what is selected, without going through
    /// <see cref="ProcGrid_SelectionChanged"/> (which is suppressed while we drive the grid).
    /// </summary>
    private void SyncSelectionDependentUi(ProcessInfo? selected, IReadOnlyList<ProcessInfo> selection)
    {
        KillBtn.IsEnabled = CanEndProcessSelection(selected);
        CompactView.SetEndTaskEnabled(CanEndProcessSelection(selected));
        UpdateRestartControls(selected);
        UpdateSelectionSummary(selection);
    }

    #endregion
}
