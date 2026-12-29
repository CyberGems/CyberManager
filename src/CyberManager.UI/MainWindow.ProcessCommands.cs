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

// Process and selection commands: end task, kill tree, suspend, resume, restart, priority,
// the shared action gate, result application, failure display and the context-menu
// copy / open-folder / search-online / properties commands.
public partial class MainWindow
{
    private bool CanEndProcessSelection(ProcessInfo? process) =>
        process is not null && !ProcessCommandPolicy.BlocksAction(process) &&
        !GetActiveSelection().Any(ProcessCommandPolicy.BlocksAction);

    private bool RejectBlockedProcessAction(ProcessInfo process)
    {
        if (ProcessCommandPolicy.IncludesCurrentProcess(process))
        {
            SetStatus(Strings.T("ProcessSelfActionUnavailable"));
            return true;
        }

        if (ProcessCommandPolicy.IsProtectedSystemProcess(process))
        {
            SetStatus(Strings.T("ProcessProtectedSystemUnavailable"));
            return true;
        }

        return false;
    }

    private void NewTask_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new NewTaskDialog(App.Settings, ThrottledSaveSettings) { Owner = this };
        if (ModalBackdrop.ShowModal(dialog) == true)
        {
            SetStatus(Strings.T("NewTaskOpened"));
            _ = RefreshAsync(force: true, cancellationToken: _lifetimeCts.Token);
        }
    }

    /// <summary>
    /// Process actions are awaited through the lifetime CTS, and quitting from the tray
    /// cancels and disposes it mid-flight. An OperationCanceledException or an
    /// ObjectDisposedException escaping one of the async void action handlers would crash
    /// the app on exit, so every action body routes through this guard, which swallows
    /// both only while the window is closing and lets anything else surface. The refresh
    /// loops guard themselves the same way; this is the action-side counterpart.
    /// </summary>
    internal static async Task GuardActionAsync(Func<Task> action, bool isClosed)
    {
        try
        {
            await action();
        }
        catch (OperationCanceledException) when (isClosed) { }
        catch (ObjectDisposedException) when (isClosed) { }
    }

    private async void Kill_Click(object sender, RoutedEventArgs e)
        => await GuardActionAsync(() => KillActionAsync(sender, e), _isClosed);

    private async Task KillActionAsync(object sender, RoutedEventArgs e)
    {
        // The context-menu batch item is only shown for a multi-selection, so it always routes
        // through the batch path even though the click itself targets a single row.
        var batch = ReferenceEquals(sender, ContextKillSelectionItem) ? GetActiveSelection() : null;
        if (batch is { Count: > 1 })
        {
            await KillSelectionAsync(batch);
            return;
        }

        var selection = GetActiveSelection();
        if (selection.Count > 1)
        {
            await KillSelectionAsync(selection);
            return;
        }

        var s = GetActionTarget(sender);
        if (s == null || s.IsTerminating || s.Status == "Exited") return;
        if (RejectBlockedProcessAction(s)) return;

        if (s.IsGroupParent && s.InstanceCount > 1)
        {
            var msg = Strings.T("KillGroupConfirm", s.InstanceCount, s.Name);
            if (ConfirmDialog.ShowProcess(this, Strings.T("Kill"), msg, s.ExePath, Strings.T("Kill"), Strings.T("Cancel"), isDanger: true, confirmationKey: "process.kill"))
            {
                var pidsToKill = s.Children.Select(c => c.Pid).ToList();
                if (!pidsToKill.Contains(s.Pid)) pidsToKill.Add(s.Pid);
                var results = await RunProcessActionsAsync(pidsToKill, ProcessActions.TryKill);
                ApplyActionResults(results);
            }
            return;
        }

        if (ConfirmDialog.ShowProcess(this, Strings.T("Kill"), Strings.T("KillConfirm", s.Name, s.Pid), s.ExePath, Strings.T("Kill"), Strings.T("Cancel"), isDanger: true, confirmationKey: "process.kill"))
        {
            var result = await Task.Run(() => ProcessActions.TryKill(s.Pid), _lifetimeCts.Token);
            ApplyActionResults(new Dictionary<int, ProcessActions.ActionResult> { [s.Pid] = result });
        }
    }

    /// <summary>
    /// Batch variant of "End Task": one confirmation summarises the whole selection, then every
    /// resolved PID is terminated in a single pass. Keeping it separate from <see cref="Kill_Click"/>
    /// preserves the per-process confirmations for the single-selection path.
    /// </summary>
    private async Task KillSelectionAsync(List<ProcessInfo> selection)
    {
        if (selection.Any(RejectBlockedProcessAction)) return;
        var pids = ResolveSelectionPids(selection);
        if (pids.Count == 0) return;

        var instances = CountSelectionInstances(selection);
        var message = Strings.T("KillSelectionConfirm", selection.Count, instances);
        if (!ConfirmDialog.ShowProcess(
                this,
                Strings.T("Kill"),
                message,
                exePath: null!,
                okText: Strings.T("Kill"),
                cancelText: Strings.T("Cancel"),
                isDanger: true,
                confirmationKey: "process.kill-selection"))
        {
            return;
        }

        var results = await RunProcessActionsAsync(pids, ProcessActions.TryKill);
        ApplyActionResults(results);
        SetStatus(Strings.T("KillSelectionDone", results.Values.Count(result => result.Succeeded)));
    }

    /// <summary>
    /// The rows the current action should apply to: the multi-selection of the grid that has
    /// focus, falling back to whichever grid is visible. A context-menu action keeps using its
    /// own target so right-clicking a row never surprises the user by acting on other rows.
    /// </summary>
    private List<ProcessInfo> GetActiveSelection()
    {
        var grid = _isCompactMode ? CompactView.ProcessGrid : ProcGrid;

        // A panel that lost keyboard focus (an open context menu, for instance) still holds the
        // authoritative selection, so a non-empty selection wins over the focus heuristic.
        if (grid.SelectedItems.Count > 0)
        {
            return GetMultiSelection(grid);
        }

        if (grid.IsKeyboardFocusWithin)
        {
            return GetMultiSelection(grid);
        }

        return GetMultiSelection(ProcGrid);
    }

    private async void KillTree_Click(object sender, RoutedEventArgs e)
        => await GuardActionAsync(() => KillTreeActionAsync(sender, e), _isClosed);

    private async Task KillTreeActionAsync(object sender, RoutedEventArgs e)
    {
        var s = GetActionTarget(sender);
        if (s == null || s.IsTerminating || s.Status == "Exited") return;
        if (RejectBlockedProcessAction(s)) return;
        if (ConfirmDialog.ShowProcess(this, Strings.T("KillTree"), Strings.T("KillTreeConfirm", s.Name), s.ExePath, Strings.T("KillTree"), Strings.T("Cancel"), isDanger: true, confirmationKey: "process.kill-tree"))
        {
            var roots = ProcessCommandPolicy.ResolveKillTreeRoots(s);
            var results = await RunProcessActionsAsync(roots, ProcessActions.TryKillTree);
            ProcessCommandPolicy.ExpandKillTreeResults(s, roots, results);
            ApplyActionResults(results);
        }
    }

    private async void Suspend_Click(object sender, RoutedEventArgs e)
        => await GuardActionAsync(() => SuspendActionAsync(sender, e), _isClosed);

    private async Task SuspendActionAsync(object sender, RoutedEventArgs e)
    {
        var s = GetActionTarget(sender);
        if (s == null) return;
        if (RejectBlockedProcessAction(s)) return;

        if (s.IsGroupParent && s.InstanceCount > 1)
        {
            var msg = Strings.T("SuspendGroupConfirm", s.InstanceCount, s.Name);
            if (ConfirmDialog.ShowProcess(this, Strings.T("Suspend"), msg, s.ExePath, Strings.T("Suspend"), Strings.T("Cancel"), isDanger: false, confirmationKey: "process.suspend"))
            {
                var results = await RunProcessActionsAsync(s.Children.Select(c => c.Pid), ProcessActions.TrySuspend);
                foreach (var c in s.Children)
                {
                    if (results.TryGetValue(c.Pid, out var result) && result.Succeeded)
                    {
                        SetProcessSuspended(c, suspended: true);
                    }
                }
                s.Status = s.Children.All(c => c.Status == "Suspended") ? "Suspended" : "Running";
                s.DimWhenSuspended = App.Settings.ShowSuspended && s.Status == "Suspended";
                ApplySortingAndFilter();
                ShowActionFailures(results.Values);
            }
            return;
        }

        if (ConfirmDialog.ShowProcess(this, Strings.T("Suspend"), Strings.T("SuspendConfirm", s.Name, s.Pid), s.ExePath, Strings.T("Suspend"), Strings.T("Cancel"), isDanger: false, confirmationKey: "process.suspend"))
        {
            var result = await Task.Run(() => ProcessActions.TrySuspend(s.Pid), _lifetimeCts.Token);
            if (result.Succeeded)
            {
                SetProcessSuspended(s, suspended: true);
            }
            else ShowActionFailures(new[] { result });
        }
    }

    private async void Resume_Click(object sender, RoutedEventArgs e)
        => await GuardActionAsync(() => ResumeActionAsync(sender, e), _isClosed);

    private async Task ResumeActionAsync(object sender, RoutedEventArgs e)
    {
        var s = GetActionTarget(sender);
        if (s == null) return;
        if (RejectBlockedProcessAction(s)) return;

        if (s.IsGroupParent && s.InstanceCount > 1)
        {
            var msg = Strings.T("ResumeGroupConfirm", s.InstanceCount, s.Name);
            if (ConfirmDialog.ShowProcess(this, Strings.T("Resume"), msg, s.ExePath, Strings.T("Resume"), Strings.T("Cancel"), isDanger: false, confirmationKey: "process.resume"))
            {
                var results = await RunProcessActionsAsync(s.Children.Select(c => c.Pid), ProcessActions.TryResume);
                foreach (var c in s.Children)
                {
                    if (results.TryGetValue(c.Pid, out var result) && result.Succeeded)
                    {
                        SetProcessSuspended(c, suspended: false);
                    }
                }
                s.Status = s.Children.Any(c => c.Status == "Running") ? "Running" : "Suspended";
                s.DimWhenSuspended = App.Settings.ShowSuspended && s.Status == "Suspended";
                ApplySortingAndFilter();
                ShowActionFailures(results.Values);
            }
            return;
        }

        if (ConfirmDialog.ShowProcess(this, Strings.T("Resume"), Strings.T("ResumeConfirm", s.Name, s.Pid), s.ExePath, Strings.T("Resume"), Strings.T("Cancel"), isDanger: false, confirmationKey: "process.resume"))
        {
            var result = await Task.Run(() => ProcessActions.TryResume(s.Pid), _lifetimeCts.Token);
            if (result.Succeeded)
            {
                SetProcessSuspended(s, suspended: false);
            }
            else ShowActionFailures(new[] { result });
        }
    }

    private void SetProcessSuspended(ProcessInfo process, bool suspended)
    {
        if (suspended) _suspendedProcesses.Mark(process);
        else _suspendedProcesses.Clear(process);

        process.Status = suspended ? "Suspended" : "Running";
        process.DimWhenSuspended = suspended && App.Settings.ShowSuspended;

        var inAll = _all.FirstOrDefault(x => x.Pid == process.Pid && x.StartTime == process.StartTime);
        if (inAll != null && !ReferenceEquals(inAll, process))
        {
            inAll.Status = process.Status;
            inAll.DimWhenSuspended = process.DimWhenSuspended;
        }
    }

    private async void Restart_Click(object sender, RoutedEventArgs e)
        => await GuardActionAsync(() => RestartActionAsync(sender, e), _isClosed);

    private async Task RestartActionAsync(object sender, RoutedEventArgs e)
    {
        var s = GetActionTarget(sender);
        if (s == null) return;
        if (RejectBlockedProcessAction(s)) return;

        if (IsPackagedApp(s.ExePath))
        {
            ShowRestartUnavailable(Strings.T("RestartPackagedUnsupported"));
            return;
        }

        if (string.IsNullOrWhiteSpace(s.ExePath))
        {
            ShowRestartUnavailable(Strings.T("RestartUnavailable"));
            return;
        }

        if (s.IsGroupParent && s.InstanceCount > 1)
        {
            // Group restart: relaunch each instance from its own executable, then terminate it.
            if (ConfirmDialog.ShowProcess(this, Strings.T("Restart"), Strings.T("RestartConfirm", s.Name, s.Pid), s.ExePath, Strings.T("Restart"), Strings.T("Cancel"), isDanger: false, confirmationKey: "process.restart"))
            {
                var pidsToRestart = s.Children.Select(c => c.Pid).ToList();
                if (!pidsToRestart.Contains(s.Pid)) pidsToRestart.Add(s.Pid);
                var results = await RunProcessActionsAsync(pidsToRestart, pid =>
                {
                    var target = _all.FirstOrDefault(p => p.Pid == pid);
                    return ProcessActions.TryRestart(pid, target?.ExePath ?? s.ExePath);
                });
                ApplyActionResults(results);
            }
            return;
        }

        if (ConfirmDialog.ShowProcess(this, Strings.T("Restart"), Strings.T("RestartConfirm", s.Name, s.Pid), s.ExePath, Strings.T("Restart"), Strings.T("Cancel"), isDanger: false, confirmationKey: "process.restart"))
        {
            var exePath = s.ExePath;
            var result = await Task.Run(() => ProcessActions.TryRestart(s.Pid, exePath), _lifetimeCts.Token);
            ApplyActionResults(new Dictionary<int, ProcessActions.ActionResult> { [s.Pid] = result });
        }
    }

    /// <summary>
    /// A process image living under WindowsApps belongs to a packaged (UWP / Microsoft Store)
    /// app, which cannot be relaunched by executing its image path.
    /// </summary>
    private static bool IsPackagedApp(string? exePath) =>
        !string.IsNullOrEmpty(exePath) &&
        exePath.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase);

    private static bool CanRestart(ProcessInfo? process) => GetRestartDisabledReason(process) == null;

    /// <summary>
    /// Returns <c>null</c> when the process can be restarted, otherwise a localized reason
    /// explaining why the action is unavailable. Used to keep the restart controls' tooltips
    /// informative instead of leaving users guessing.
    /// </summary>
    private static string? GetRestartDisabledReason(ProcessInfo? process)
    {
        // No selection is not a limitation worth explaining: the caller falls back to the
        // plain informative tooltip in that case.
        if (process == null) return null;
        if (ProcessCommandPolicy.IncludesCurrentProcess(process)) return Strings.T("ProcessSelfActionUnavailable");
        if (ProcessCommandPolicy.IsProtectedSystemProcess(process)) return Strings.T("ProcessProtectedSystemUnavailable");
        if (string.IsNullOrWhiteSpace(process.ExePath)) return Strings.T("RestartHintNoPath");
        if (IsPackagedApp(process.ExePath)) return Strings.T("RestartHintPackaged");
        if (IsSuspended(process)) return Strings.T("RestartHintSuspended");
        return null;
    }

    private void UpdateRestartControls(ProcessInfo? process)
    {
        // When nothing is selected the button stays disabled, but the tooltip remains purely
        // informative (name + shortcut) instead of showing a reason that would look confusing.
        var reason = GetRestartDisabledReason(process);
        var enabled = process != null && reason == null;
        object tooltip = reason is null
            ? HotkeyToolTipContent.WithShortcut(Strings.T("Restart"), KeyboardShortcuts.RestartProcess)
            : reason;

        RestartBtn.IsEnabled = enabled;
        RestartBtn.ToolTip = tooltip;

        CompactView.SetRestartState(enabled, reason);
        if (ProcContextMenu != null)
        {
            ContextRestartItem.IsEnabled = enabled;
            ContextRestartItem.ToolTip = reason;
        }
    }

    private void ShowRestartUnavailable(string message)
    {
        SetStatus(message);
        ConfirmDialog.Show(
            this,
            Strings.T("ProcessActionFailed"),
            message,
            Strings.T("Ok"),
            null,
            ConfirmIconType.Warning);
    }

    private bool _syncingRowFontSize;

    /// <summary>
    /// Single entry point for the row text size: the full footer slider, the compact footer
    /// slider and the persisted setting all flow through here so both modes stay in sync.
    /// </summary>
    private void SetRowFontSize(double value, bool persist)
    {
        if (_syncingRowFontSize) return;
        var size = Math.Clamp(Math.Round(value), 11, 17);
        _syncingRowFontSize = true;
        try
        {
            if (persist) App.Settings.RowFontSize = size;
            if (FontSizeSlider is not null) FontSizeSlider.Value = size;
            if (ProcGrid is not null) ProcGrid.FontSize = size;
            if (FontSizeLabel is not null) FontSizeLabel.Text = $"{size:F0}px";
            if (CompactView is not null) CompactView.RowFontSize = size;
        }
        finally
        {
            _syncingRowFontSize = false;
        }
        if (persist) ThrottledSaveSettings();
    }

    private void FontSizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (ProcGrid == null || FontSizeLabel == null || _syncingRowFontSize) return;
        SetRowFontSize(e.NewValue, persist: true);
    }

    private void PriorityRealTime_Click(object sender, RoutedEventArgs e) => SetPriority(ProcessPriorityClass.RealTime, sender);
    private void PriorityHigh_Click(object sender, RoutedEventArgs e) => SetPriority(ProcessPriorityClass.High, sender);
    private void PriorityAboveNormal_Click(object sender, RoutedEventArgs e) => SetPriority(ProcessPriorityClass.AboveNormal, sender);
    private void PriorityNormal_Click(object sender, RoutedEventArgs e) => SetPriority(ProcessPriorityClass.Normal, sender);
    private void PriorityBelowNormal_Click(object sender, RoutedEventArgs e) => SetPriority(ProcessPriorityClass.BelowNormal, sender);
    private void PriorityIdle_Click(object sender, RoutedEventArgs e) => SetPriority(ProcessPriorityClass.Idle, sender);

    private async void SetPriority(ProcessPriorityClass priority, object source)
        => await GuardActionAsync(() => SetPriorityActionAsync(priority, source), _isClosed);

    private async Task SetPriorityActionAsync(ProcessPriorityClass priority, object source)
    {
        var s = GetActionTarget(source);
        if (s == null) return;
        if (RejectBlockedProcessAction(s)) return;

        if (s.IsGroupParent && s.InstanceCount > 1)
        {
            var results = await RunProcessActionsAsync(s.Children.Select(c => c.Pid), pid => ProcessActions.TrySetPriority(pid, priority));
            foreach (var c in s.Children)
            {
                if (results.TryGetValue(c.Pid, out var result) && result.Succeeded)
                {
                    c.Priority = priority;
                    var inAll = _all.FirstOrDefault(x => x.Pid == c.Pid);
                    if (inAll != null) inAll.Priority = priority;
                }
            }
            ApplySortingAndFilter();
            ShowActionFailures(results.Values);
            return;
        }

        var singleResult = await Task.Run(() => ProcessActions.TrySetPriority(s.Pid, priority), _lifetimeCts.Token);
        if (singleResult.Succeeded)
        {
            s.Priority = priority;
            var inAll = _all.FirstOrDefault(x => x.Pid == s.Pid);
            if (inAll != null) inAll.Priority = priority;
        }
        else
        {
            ShowActionFailures(new[] { singleResult });
        }
    }

    private async Task<Dictionary<int, ProcessActions.ActionResult>> RunProcessActionsAsync(
        IEnumerable<int> processIds,
        Func<int, ProcessActions.ActionResult> action)
    {
        await _processActionGate.WaitAsync(_lifetimeCts.Token);
        try
        {
            var results = new System.Collections.Concurrent.ConcurrentDictionary<int, ProcessActions.ActionResult>();
            var ids = processIds.Distinct().ToArray();
            await Task.Run(() =>
            {
                Parallel.ForEach(
                    ids,
                    new ParallelOptions
                    {
                        MaxDegreeOfParallelism = 4,
                        CancellationToken = _lifetimeCts.Token
                    },
                    pid => results[pid] = action(pid));
            }, _lifetimeCts.Token);
            return results.ToDictionary(pair => pair.Key, pair => pair.Value);
        }
        finally
        {
            _processActionGate.Release();
        }
    }

    private void ApplyActionResults(IReadOnlyDictionary<int, ProcessActions.ActionResult> results)
    {
        var successfulPids = results
            .Where(pair => pair.Value.Succeeded)
            .Select(pair => pair.Key)
            .ToHashSet();

        var now = DateTime.UtcNow;
        foreach (var pid in successfulPids)
        {
            var exiting = _all.FirstOrDefault(p => p.Pid == pid);
            if (exiting != null)
            {
                _terminatedProcesses.Mark(exiting);
                var identity = new ProcessIdentity(exiting.Pid, exiting.StartTime);
                var exitingCopy = new ProcessInfo
                {
                    Pid = exiting.Pid,
                    ParentPid = exiting.ParentPid,
                    Name = exiting.Name,
                    FriendlyName = exiting.FriendlyName,
                    ExePath = exiting.ExePath,
                    UserName = exiting.UserName,
                    Status = "Exited",
                    IsTerminating = true,
                    CpuPercent = 0,
                    WorkingSetBytes = exiting.WorkingSetBytes,
                    PrivateBytes = exiting.PrivateBytes,
                    ThreadCount = exiting.ThreadCount,
                    StartTime = exiting.StartTime,
                    Priority = exiting.Priority,
                    MainWindowTitle = exiting.MainWindowTitle
                };
                _exitingProcesses[identity] = (exitingCopy, now.AddSeconds(1.8));
            }
        }

        if (successfulPids.Count > 0)
        {
            _all = _all.Where(process => !successfulPids.Contains(process.Pid))
                .Concat(_exitingProcesses.Values.Select(v => v.Info))
                .ToList();
            ApplySortingAndFilter();
        }

        ShowActionFailures(results.Values);
    }

    private void ShowActionFailures(IEnumerable<ProcessActions.ActionResult> results)
    {
        var issues = results
            .Where(result => !result.Succeeded || result.UsedFallback)
            .Select(LocalizeIssue)
            .Where(message => !string.IsNullOrWhiteSpace(message))
            .Distinct()
            .ToList();

        if (issues.Count == 0) return;

        SetStatus(issues[0]!);
        ConfirmDialog.Show(
            this,
            Strings.T("ProcessActionFailed"),
            string.Join(Environment.NewLine, issues.Take(3)),
            Strings.T("Ok"),
            null,
            ConfirmIconType.Warning);
    }

    /// <summary>
    /// Engine failures carry a stable error code naming a catalog key, so the user reads
    /// the failure in the interface language. Results without a code (raw OS or .NET
    /// exception text, which the platform already localizes when it can) fall back to the
    /// diagnostic message the engine produced.
    /// </summary>
    private static string LocalizeIssue(ProcessActions.ActionResult result)
    {
        if (!string.IsNullOrEmpty(result.ErrorCode))
        {
            var direct = Strings.Get(result.ErrorCode);
            if (direct != result.ErrorCode)
            {
                return string.IsNullOrEmpty(result.ErrorArg)
                    ? direct
                    : Strings.T(result.ErrorCode, result.ErrorArg);
            }
        }

        return result.ErrorMessage ?? string.Empty;
    }

    private void CopyPath_Click(object sender, RoutedEventArgs e)
    {
        var s = GetActionTarget(sender);
        if (s == null) return;
        var textToCopy = !string.IsNullOrEmpty(s.ExePath) ? s.ExePath : s.Name;
        try
        {
            Clipboard.SetText(textToCopy);
            SetStatus(Strings.T("PathCopied"));
        }
        catch { }
    }

    private void CopyInfo_Click(object sender, RoutedEventArgs e)
    {
        var s = GetActionTarget(sender);
        if (s == null) return;
        CopyProcessInfoToClipboard(s);
    }

    private void CopyProcessInfoToClipboard(ProcessInfo s)
    {
        try
        {
            Clipboard.SetText(ProcessSummaryText.Build(s));
            SetStatus(Strings.T("ProcessInfoCopied"));
        }
        catch { }
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        var s = GetActionTarget(sender);
        if (s == null || string.IsNullOrEmpty(s.ExePath)) return;
        try
        {
            var startInfo = new ProcessStartInfo { FileName = "explorer.exe" };
            startInfo.ArgumentList.Add("/select,");
            startInfo.ArgumentList.Add(s.ExePath);
            Process.Start(startInfo)?.Dispose();
        }
        catch { }
    }

    private void SearchOnline_Click(object sender, RoutedEventArgs e)
    {
        var s = GetActionTarget(sender);
        if (s == null) return;
        try { Process.Start(new ProcessStartInfo($"https://www.google.com/search?q={Uri.EscapeDataString(s.Name)}") { UseShellExecute = true }); } catch { }
    }

    private void Properties_Click(object sender, RoutedEventArgs e)
    {
        var process = GetActionTarget(sender);
        if (process == null) return;

        var dialog = new ProcessPropertiesWindow(process) { Owner = this };
        ModalBackdrop.ShowModal(dialog);
    }
}
