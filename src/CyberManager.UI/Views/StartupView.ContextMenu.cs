using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using CyberManager.Common.I18n;
using CyberManager.UI.Services;
using CyberManager.Common.Models;
using CyberManager.Core.Engine;

namespace CyberManager.UI.Views;

public partial class StartupView
{
    private readonly IStartupFileActions _fileActions;
    private int _contextTargetVersion;
    private string? _contextFileTarget;
    private bool _resolvingContextFile;
    private StartupRowViewModel? SelectedEntry => StartupGrid.SelectedItem as StartupRowViewModel;

    private void StartupGrid_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        var keyboard = e.CursorLeft < 0 && e.CursorTop < 0;
        var container = e.OriginalSource is DependencyObject source ? ItemsControl.ContainerFromElement(StartupGrid, source) as DataGridRow : null;
        var row = keyboard ? SelectedEntry : container?.Item as StartupRowViewModel;
        e.Handled = !PrepareContextMenu(row);
        if (e.Handled) return;
        container?.Focus();
        _ = RefreshContextTargetAsync();
    }

    internal bool PrepareContextMenu(StartupRowViewModel? row)
    {
        if (row == null || !StartupGrid.Items.Contains(row)) return false;
        StartupGrid.SelectedItem = row;
        UpdateActionButtons();
        return true;
    }

    private void InvalidateContextTarget()
    {
        _contextTargetVersion++;
        _contextFileTarget = null;
        _resolvingContextFile = false;
    }

    internal async Task RefreshContextTargetAsync()
    {
        var version = ++_contextTargetVersion;
        var row = SelectedEntry;
        _contextFileTarget = null;
        _resolvingContextFile = row != null;
        UpdateContextFileButtons();
        if (row == null) return;
        try
        {
            // File probes, including network paths, never block opening the menu.
            var path = await Task.Run(() => _fileActions.ResolveTarget(row.Entry));
            if (version != _contextTargetVersion || !ReferenceEquals(row, SelectedEntry)) return;
            _contextFileTarget = path;
        }
        catch (Exception error)
        {
            if (version == _contextTargetVersion) ShowContextError(error);
        }
        finally
        {
            if (version == _contextTargetVersion)
            {
                _resolvingContextFile = false;
                UpdateContextFileButtons();
            }
        }
    }

    private void UpdateContextFileButtons()
    {
        ContextCopyPathItem.IsEnabled = SelectedEntry is { } selected && !_isChanging && !_isLoading && GetCopyText(selected.Entry, false) != null;
        ContextCopyCommandItem.IsEnabled = SelectedEntry is { } commandRow && !_isChanging && !_isLoading && GetCopyText(commandRow.Entry, true) != null;
        var available = _contextFileTarget != null && SelectedEntry != null && !_isChanging && !_isLoading;
        ContextLocationItem.IsEnabled = ContextPropertiesItem.IsEnabled = available;
        var hint = SelectedEntry != null && !_resolvingContextFile && _contextFileTarget == null ? Strings.T("StartupFileUnavailable") : null;
        ContextLocationItem.ToolTip = ContextPropertiesItem.ToolTip = hint;
    }

    private async void ContextLocation_Click(object sender, RoutedEventArgs e) => await RunFileActionAsync(properties: false);
    private async void ContextProperties_Click(object sender, RoutedEventArgs e) => await RunFileActionAsync(properties: true);
    internal async Task RunFileActionAsync(bool properties)
    {
        if (_isChanging || _isLoading || SelectedEntry is not { } row) return;
        var version = _contextTargetVersion;
        try
        {
            var path = await Task.Run(() => _fileActions.ResolveTarget(row.Entry));
            if (version != _contextTargetVersion || !ReferenceEquals(row, SelectedEntry)) return;
            if (path == null)
            {
                _contextFileTarget = null;
                UpdateContextFileButtons();
                StatusText.Text = Strings.T("StartupFileUnavailable");
                return;
            }
            if (properties)
            {
                var owner = Window.GetWindow(this);
                _fileActions.ShowProperties(path, owner == null ? IntPtr.Zero : new WindowInteropHelper(owner).Handle);
            }
            else _fileActions.OpenLocation(path);
        }
        catch (Exception error) { ShowContextError(error); }
    }

    private void ContextSearch_Click(object sender, RoutedEventArgs e)
    {
        if (_isChanging || _isLoading || SelectedEntry is not { } row) return;
        try { _fileActions.SearchOnline(row.Name); }
        catch (Exception error) { ShowContextError(error); }
    }
    // Copying a missing target is useful too; no file probe or command execution is needed.
    internal static string? GetCopyText(StartupAppInfo entry, bool command)
    {
        if (command) return string.IsNullOrWhiteSpace(entry.Command) ? null : entry.Command;
        var path = StartupAppsCollector.ExtractExecutablePath(entry.Command);
        return path != null && System.IO.Path.IsPathFullyQualified(path) ? path : null;
    }

    private void ContextCopyPath_Click(object sender, RoutedEventArgs e) => CopyStartupText(false);
    private void ContextCopyCommand_Click(object sender, RoutedEventArgs e) => CopyStartupText(true);
    private void CopyStartupText(bool command)
    {
        if (_isChanging || _isLoading || SelectedEntry is not { } row || GetCopyText(row.Entry, command) is not { } text) return;
        try
        {
            Clipboard.SetText(text);
            StatusText.Text = Strings.T(command ? "StartupCommandCopied" : "PathCopied");
        }
        catch (Exception error) { ShowContextError(error); }
    }

    private void ShowContextError(Exception error) => StatusText.Text = Strings.T("StartupExternalActionFailed", error.Message);
}
