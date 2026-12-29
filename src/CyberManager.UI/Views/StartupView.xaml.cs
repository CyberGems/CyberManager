using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using CyberManager.Common.I18n;
using CyberManager.Common.Models;
using CyberManager.Core.Engine;
using CyberManager.UI.Dialogs;
using CyberManager.UI.Services;

namespace CyberManager.UI.Views;

public partial class StartupView : UserControl
{
    private readonly Func<IReadOnlyList<StartupAppInfo>> _collectStartupApps;
    private readonly Func<StartupRemovalUndo?> _getLastRemoval;
    private readonly StartupRemovalController _removals = new();
    private StartupRemovalUndo? _lastRemoval;
    private bool _isChanging;
    private IReadOnlyList<StartupAppInfo> _entries = Array.Empty<StartupAppInfo>();
    private IReadOnlyList<StartupRowViewModel> _rows = Array.Empty<StartupRowViewModel>();
    private bool _hasLoaded;
    private bool _isLoading;
    private bool _reloadPending;
    private bool _localizing;
    public event Action<StartupEntryFilter>? FilterPreferenceChanged;

    public StartupView() : this(new StartupFileActions()) { }

    internal StartupView(
        IStartupFileActions fileActions,
        Func<IReadOnlyList<StartupAppInfo>>? collect = null,
        Func<StartupRemovalUndo?>? getLastRemoval = null)
    {
        _fileActions = fileActions;
        _collectStartupApps = collect ?? new StartupAppsCollector().Collect;
        _getLastRemoval = getLastRemoval ?? _removals.GetLastRemoval;
        InitializeComponent();
        RefreshLocalization();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) return;
            StartupMenu.IsOpen = false;
            InvalidateContextTarget();
        };
    }

    /// <summary>
    /// Re-reads the entries when the tab becomes visible and after every change. Startup data is
    /// static between installs, so there is no timer and no background polling. The collection
    /// itself runs on a background thread: the registry reads and the per-entry version lookups
    /// can be slow enough to freeze the tab on a loaded machine.
    /// </summary>
    public void Activate()
    {
        StatusText.Text = string.Empty;
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_isLoading)
        {
            // A request landed while a read was in flight. The collector caches publishers in
            // a plain dictionary, so two concurrent reads are not safe; one pending pass covers
            // every request that arrived during the current one.
            _reloadPending = true;
            return;
        }

        _isLoading = true;
        try
        {
            var showProgress = !_hasLoaded;
            if (showProgress) StatusText.Text = Strings.T("StartupLoading");
            var entries = await Task.Run(_collectStartupApps);
            _lastRemoval = await Task.Run(_getLastRemoval);
            ApplyEntries(entries);
            if (showProgress) StatusText.Text = string.Empty;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Startup collection failed: {ex}");
            StatusText.Text = Strings.T("StartupLoadFailed");
        }
        finally
        {
            _isLoading = false;
            UpdateActionButtons();
            if (_reloadPending)
            {
                _reloadPending = false;
                _ = LoadAsync();
            }
        }
    }

    public void RefreshLocalization()
    {
        _localizing = true;
        var filter = Math.Max(0, StateFilter.SelectedIndex);
        StateFilter.ItemsSource = new[] { Strings.T("StartupFilterAll"), Strings.T("StartupFilterEnabled"), Strings.T("StartupFilterDisabled"), Strings.T("StartupFilterMissing") };
        StateFilter.SelectedIndex = filter;
        TitleText.Text = Strings.T("StartupTitle");
        SubtitleText.Text = Strings.T("StartupSubtitle");
        NameColumn.Header = Strings.T("StartupName");
        PublisherColumn.Header = Strings.T("StartupPublisher");
        SourceColumn.Header = Strings.T("StartupSource");
        StatusColumn.Header = Strings.T("Status");
        AutomationProperties.SetName(SearchBox, Strings.T("StartupSearch"));
        SearchHint.Text = Strings.T("StartupSearchPlaceholder");
        SearchHint.Visibility = string.IsNullOrEmpty(SearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        EmptyStateText.Text = Strings.T("StartupEmpty");
        BackupNotice.Text = Strings.T("StartupBackupNotice");
        BackupDetailsButton.Content = Strings.T("StartupBackupDetails");
        ToggleButton.ToolTip = Strings.T("StartupSelectRow");
        UndoButton.ToolTip = Strings.T("StartupUndoTooltip");
        UndoLabel.Text = Strings.T("StartupActionUndo");
        RemoveLabel.Text = Strings.T("StartupActionRemove");
        UndoRemovalLabel.Text = Strings.T("StartupUndoRemoval");
        AutomationProperties.SetName(StartupGrid, Strings.T("StartupTitle"));
        _localizing = false;

        // Source and state labels are localized, so the rows must be rebuilt on a language change.
        if (_hasLoaded) Populate();
        else UpdateActionButtons();
    }

    internal void ApplyEntries(IReadOnlyList<StartupAppInfo> entries)
    {
        _entries = entries;
        _hasLoaded = true;
        Populate();
    }

    private void Populate()
    {
        _rows = _entries
            .Select(entry => new StartupRowViewModel(
                entry,
                string.IsNullOrWhiteSpace(entry.Publisher) ? Strings.T("Unknown") : entry.Publisher,
                Strings.T(SourceKey(entry.Source)),
                entry.IsEnabled ? Strings.T("StartupEnabled") : Strings.T("StartupDisabled")))
            .ToList();

        ApplyFilter();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        SearchHint.Visibility = string.IsNullOrEmpty(SearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        ClearSearch.Visibility = string.IsNullOrEmpty(SearchBox.Text) ? Visibility.Collapsed : Visibility.Visible;
        ApplyFilter();
    }

    private void ClearSearch_Click(object sender, RoutedEventArgs e) => SearchBox.Clear();
    private void StateFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_localizing) return;
        ApplyFilter();
        FilterPreferenceChanged?.Invoke((StartupEntryFilter)Math.Max(0, StateFilter.SelectedIndex));
    }

    public void RestoreFilterPreference(StartupEntryFilter filter)
    {
        _localizing = true;
        StateFilter.SelectedIndex = (int)(Enum.IsDefined(filter) ? filter : StartupEntryFilter.All);
        _localizing = false;
        ApplyFilter();
    }

    // Combine the selected state filter with localized row text and switch state.
    private void ApplyFilter()
    {
        var query = SearchBox.Text?.Trim() ?? string.Empty;
        var filter = (StartupEntryFilter)Math.Max(0, StateFilter.SelectedIndex);
        var rows = _rows.Where(row => row.Matches(query, filter)).ToList();

        StartupGrid.ItemsSource = rows;
        CountText.Text = Strings.T("StartupCount", rows.Count);
        EmptyStateText.Text = Strings.T(_rows.Count > 0 && (query.Length > 0 || filter != StartupEntryFilter.All) ? "StartupNoMatches" : "StartupEmpty");
        EmptyStateText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateActionButtons();
    }

    private void BackupDetailsButton_Click(object sender, RoutedEventArgs e)
    {
        var directory = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CyberManager");
        ConfirmDialog.Show(Window.GetWindow(this), Strings.T("StartupBackupDetails"),
            Strings.T("StartupBackupDetailsBody", directory), Strings.T("Ok"), null, iconType: ConfirmIconType.Info);
    }

    private void StartupGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        InvalidateContextTarget();
        UpdateActionButtons();
    }

    private void UpdateActionButtons()
    {
        var row = StartupGrid.SelectedItem as StartupRowViewModel;
        ToggleButton.IsEnabled = row is not null && !_isChanging && !_isLoading;
        ToggleLabel.Text = row is null
            ? Strings.T("StartupActionChange")
            : Strings.T(row.Entry.IsEnabled ? "StartupActionDisable" : "StartupActionEnable");
        UndoButton.IsEnabled = row is not null && !_isChanging && !_isLoading && StartupAppsController.HasUndoableChange(row.Entry);
        RemoveButton.Visibility = row?.IsTargetMissing == true && StartupRemovalController.SupportsRemoval(row.Entry.Source)
            ? Visibility.Visible : Visibility.Collapsed;
        RemoveButton.IsEnabled = !_isChanging && !_isLoading;
        UndoRemovalButton.Visibility = _lastRemoval is null ? Visibility.Collapsed : Visibility.Visible;
        UndoRemovalButton.IsEnabled = !_isChanging && !_isLoading;
        UndoRemovalButton.ToolTip = _lastRemoval is { } removal ? Strings.T("StartupUndoRemovalTooltip", removal.Name) : null;
        ContextToggleItem.Header = ToggleLabel.Text;
        ContextToggleItem.IsEnabled = ToggleButton.IsEnabled;
        ContextUndoItem.IsEnabled = UndoButton.IsEnabled;
        ContextRemoveItem.Visibility = RemoveButton.Visibility;
        ContextRemoveItem.IsEnabled = RemoveButton.IsEnabled && row?.IsTargetMissing == true;
        ContextSearchItem.IsEnabled = row != null && !_isChanging && !_isLoading;
        UpdateContextFileButtons();
        if (row == null) StartupMenu.IsOpen = false;
    }

    private async void RemoveButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isChanging || _isLoading || StartupGrid.SelectedItem is not StartupRowViewModel { IsTargetMissing: true } row) return;
        if (!ConfirmDialog.Show(Window.GetWindow(this), Strings.T("StartupActionRemove"),
            Strings.T("StartupRemoveConfirm", row.Name), Strings.T("StartupActionRemove"), Strings.T("Cancel"), isDanger: true, confirmationKey: "startup.remove")) return;
        await ChangeRemovalAsync(() => _removals.Remove(row.Entry));
    }

    private async void UndoRemovalButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isChanging || _isLoading || _lastRemoval is not { } removal) return;
        if (!ConfirmDialog.Show(Window.GetWindow(this), Strings.T("StartupUndoRemoval"),
            Strings.T("StartupUndoRemovalConfirm", removal.Name), Strings.T("StartupActionUndo"), Strings.T("Cancel"),
            iconType: ConfirmIconType.Info, confirmationKey: "startup.undo-removal")) return;
        await ChangeRemovalAsync(() => _removals.UndoRemoval(removal.Id));
    }

    private async Task ChangeRemovalAsync(Func<StartupRemovalResult> change)
    {
        _isChanging = true;
        StartupGrid.IsEnabled = false;
        ToggleButton.IsEnabled = false;
        UndoButton.IsEnabled = false;
        UpdateActionButtons();
        try
        {
            var result = await Task.Run(change);
            await LoadAsync();
            StatusText.Text = result.Name is { } name ? Strings.T(result.StatusKey, name) : Strings.T(result.StatusKey);
        }
        finally
        {
            _isChanging = false;
            StartupGrid.IsEnabled = true;
            UpdateActionButtons();
        }
    }

    private void ToggleButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isChanging || _isLoading || StartupGrid.SelectedItem is not StartupRowViewModel row) return;
        ToggleEntry(row.Entry);
    }

    // The inline switch shares the toolbar's confirm-then-write flow. It reverts
    // to the entry's real state first, so a cancelled confirmation never leaves
    // the switch showing a state Windows does not have.
    private void StartupToggleSwitch_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox toggle || toggle.DataContext is not StartupRowViewModel row) return;
        toggle.IsChecked = row.Entry.IsEnabled;
        StartupGrid.SelectedItem = row;
        ToggleEntry(row.Entry);
    }

    private void ToggleEntry(StartupAppInfo entry)
    {
        var enabling = !entry.IsEnabled;
        var action = Strings.T(enabling ? "StartupActionEnable" : "StartupActionDisable");
        var message = Strings.T(enabling ? "StartupEnableConfirm" : "StartupDisableConfirm", entry.Name);

        var confirmed = ConfirmDialog.Show(
            Window.GetWindow(this),
            action,
            message,
            okText: action,
            cancelText: Strings.T("Cancel"),
            iconType: ConfirmIconType.Info,
            confirmationKey: enabling ? "startup.enable" : "startup.disable");

        if (!confirmed) return;

        var result = StartupAppsController.SetEnabled(entry, enabling);
        if (!result.Success)
        {
            StatusText.Text = Strings.T("StartupToggleFailed");
            return;
        }

        // Re-read instead of flipping the flag locally: the list then reflects exactly what
        // Windows will do, including entries the write could not affect.
        Activate();
        StatusText.Text = Strings.T(
            enabling ? "StartupToggleDoneEnabled" : "StartupToggleDoneDisabled",
            entry.Name);
    }

    private void UndoButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isChanging || _isLoading || StartupGrid.SelectedItem is not StartupRowViewModel row || !StartupAppsController.HasUndoableChange(row.Entry)) return;

        var entry = row.Entry;
        var action = Strings.T("StartupActionUndo");

        var confirmed = ConfirmDialog.Show(
            Window.GetWindow(this),
            action,
            Strings.T("StartupUndoConfirm", entry.Name),
            okText: action,
            cancelText: Strings.T("Cancel"),
            iconType: ConfirmIconType.Info,
            confirmationKey: "startup.undo");

        if (!confirmed) return;

        var result = StartupAppsController.UndoLastChange(entry);
        if (!result.Success)
        {
            StatusText.Text = Strings.T("StartupUndoFailed");
            return;
        }

        if (!result.Found)
        {
            StatusText.Text = Strings.T("StartupUndoNothing");
            return;
        }

        Activate();
        StatusText.Text = Strings.T(
            result.RestoredEnabled ? "StartupUndoDoneEnabled" : "StartupUndoDoneDisabled",
            entry.Name);
    }

    private static string SourceKey(StartupEntrySource source) => source switch
    {
        StartupEntrySource.RegistryUser => "StartupSourceRegistryUser",
        StartupEntrySource.RegistryMachine => "StartupSourceRegistryMachine",
        StartupEntrySource.RegistryMachine32 => "StartupSourceRegistryMachine32",
        StartupEntrySource.StartupFolderUser => "StartupSourceFolderUser",
        _ => "StartupSourceFolderCommon"
    };
}

/// <summary>Display row for the startup list. Public because WPF binds by reflection.</summary>
public sealed class StartupRowViewModel
{
    public StartupRowViewModel(StartupAppInfo entry, string publisher, string source, string status)
    {
        Entry = entry;
        Name = entry.Name;
        Publisher = publisher;
        Source = source;
        Status = status;
    }

    public StartupAppInfo Entry { get; }

    public bool IsTargetMissing => Entry.MissingTargetPath is not null;
    public string MissingTargetLabel => IsTargetMissing ? Strings.T("StartupTargetMissing") : string.Empty;
    public string MissingTargetDescription => IsTargetMissing
        ? Strings.T("StartupTargetMissingDetails", Entry.MissingTargetPath!) : string.Empty;

    /// <summary>Executable behind the entry, for the row icon; the raw command when it cannot be parsed.</summary>
    public string IconPath => StartupAppsCollector.ExtractExecutablePath(Entry.Command) ?? Entry.Command;

    public string Name { get; }
    public string Publisher { get; }
    public string Source { get; }
    public string Status { get; }
    public bool IsEnabled => Entry.IsEnabled;

    internal bool Matches(string query, StartupEntryFilter filter)
    {
        if (filter == StartupEntryFilter.Enabled && !IsEnabled ||
            filter == StartupEntryFilter.Disabled && IsEnabled ||
            filter == StartupEntryFilter.Missing && !IsTargetMissing) return false;
        query = query.Trim();
        return query.Length == 0 || Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            Publisher.Contains(query, StringComparison.OrdinalIgnoreCase) || Source.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            Status.Contains(query, StringComparison.OrdinalIgnoreCase) || MissingTargetLabel.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Accessible name for the inline switch: the app and the state it controls.</summary>
    public string ToggleAutomationName => $"{Name}: {Status}";
}
