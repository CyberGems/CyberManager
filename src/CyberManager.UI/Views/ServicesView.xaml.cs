using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using CyberManager.Common.I18n;
using CyberManager.Core.Services;
using CyberManager.UI.Dialogs;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;
using CyberManager.UI.ViewModels;

namespace CyberManager.UI.Views;

public partial class ServicesView : UserControl
{
    private readonly IWindowsServiceSource _source;
    private readonly Action<ProcessStartInfo> _launch;
    private readonly ObservableCollection<WindowsServiceRow> _rows = [];
    private readonly Dictionary<string, WindowsServiceRow> _byName = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private Window? _owner;
    private bool _loading, _busy, _localizing, _disposed;
    private int? _processFilter;
    private int _detailGeneration;
    private int _sampleGeneration;
    private bool _loadedOnce;
    private bool _measurementFrozen;
    private bool _loadFailed;
    internal int SampleCount { get; private set; }
    internal bool SamplingActive => _timer.IsEnabled;
    public event Action<int>? ProcessRequested;
    public ServicesView() : this(new WindowsServiceSource()) { }
    internal ServicesView(IWindowsServiceSource source, Action<ProcessStartInfo>? launch = null)
    {
        _source = source;
        _launch = launch ?? (info => Process.Start(info));
        InitializeComponent();
        var view = CollectionViewSource.GetDefaultView(_rows);
        view.SortDescriptions.Add(new SortDescription(nameof(WindowsServiceRow.DisplayName), ListSortDirection.Ascending));
        view.Filter = item => item is WindowsServiceRow row && row.Matches(SearchBox.Text, StateFilter.SelectedIndex, _processFilter);
        _timer.Tick += (_, _) => _ = LoadAsync();
        Loaded += View_Loaded;
        Unloaded += View_Unloaded;
        IsVisibleChanged += (_, _) => UpdateActivity();
        RefreshLocalization();
        UpdateButtons();
    }
    internal void ConfigureMeasurement(bool samplingEnabled) => _measurementFrozen = !samplingEnabled;
    private WindowsServiceRow? Selected => ServicesGrid.SelectedItem as WindowsServiceRow;
    private bool CanSample => !_disposed && IsVisible && _owner?.IsVisible == true && _owner.WindowState != WindowState.Minimized;
    private void View_Loaded(object sender, RoutedEventArgs e)
    {
        _owner = Window.GetWindow(this);
        if (_owner != null) { _owner.StateChanged += OwnerChanged; _owner.IsVisibleChanged += OwnerVisibilityChanged; }
        UpdateActivity();
    }
    private void View_Unloaded(object sender, RoutedEventArgs e)
    {
        if (_owner != null) { _owner.StateChanged -= OwnerChanged; _owner.IsVisibleChanged -= OwnerVisibilityChanged; }
        _owner = null; _timer.Stop(); _sampleGeneration++;
    }
    private void OwnerChanged(object? sender, EventArgs e) => UpdateActivity();
    private void OwnerVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e) => UpdateActivity();
    private void UpdateActivity()
    {
        if (CanSample)
        {
            if (_timer.IsEnabled) return;
            if (!_measurementFrozen) _timer.Start();
            _ = LoadAsync();
        }
        else { _timer.Stop(); MoreMenu.IsOpen = RowMenu.IsOpen = false; _sampleGeneration++; }
    }
    public void Shutdown() { _disposed = true; _timer.Stop(); MoreMenu.IsOpen = RowMenu.IsOpen = false; _sampleGeneration++; _detailGeneration++; }
    internal async Task LoadAsync()
    {
        if (_loading || !CanSample) return;
        _loading = true;
        var generation = _sampleGeneration;
        if (!_loadedOnce) StatusText.Text = Strings.T("ServicesLoading");
        try
        {
            var entries = await Task.Run(_source.Collect);
            SampleCount++;
            var recovered = _loadFailed;
            _loadFailed = false;
            if (recovered) StatusText.Text = string.Empty;
            if (generation != _sampleGeneration || !CanSample) return;
            var changed = false;
            var displayChanged = false;
            var names = entries.Select(entry => entry.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            // Keep the grid detached during the initial fill; never defer a live grid refresh.
            {
                foreach (var entry in entries)
                {
                    if (_byName.TryGetValue(entry.Name, out var row))
                    {
                        displayChanged |= row.DisplayName != entry.DisplayName;
                        changed |= row.Update(entry);
                    }
                    else { row = new(entry); _byName.Add(entry.Name, row); _rows.Add(row); changed = true; }
                }
                foreach (var row in _rows.Where(row => !names.Contains(row.Name)).ToArray())
                { _byName.Remove(row.Name); _rows.Remove(row); changed = true; }
                var view = CollectionViewSource.GetDefaultView(_rows);
                // State-only changes update cells in place. A Reset of the default
                // sorted view would rebuild visible cells on every changed sample.
                if (displayChanged || changed && (StateFilter.SelectedIndex > 0 || !string.IsNullOrEmpty(SearchBox.Text) || _processFilter.HasValue ||
                    view.SortDescriptions.Any(sort => sort.PropertyName is not (nameof(WindowsServiceRow.Name) or nameof(WindowsServiceRow.DisplayName))))) view.Refresh();
            }
            ServicesGrid.ItemsSource ??= _rows;
            if (!_loadedOnce) StatusText.Text = string.Empty;
            _loadedOnce = true;
            UpdateCount(); UpdateButtons();
        }
        catch (Exception error) { if (generation == _sampleGeneration) { _loadFailed = true; ShowError(error); } }
        finally { _loading = false; }
    }
    public void RefreshLocalization()
    {
        if (StateFilter == null) return;
        _localizing = true;
        var selected = Math.Max(0, StateFilter.SelectedIndex);
        StateFilter.ItemsSource = new[] { Strings.T("ServicesAll"), Strings.T("ServicesState4"), Strings.T("ServicesState1"), Strings.T("ServicesState7"), Strings.T("ServicesPending") };
        StateFilter.SelectedIndex = selected;
        DisplayColumn.Header = Strings.T("ServicesDisplayName"); NameColumn.Header = Strings.T("ServicesInternalName");
        StateColumn.Header = Strings.T("Status"); PidColumn.Header = Strings.T("Pid"); StartColumn.Header = Strings.T("ServicesStartType");
        foreach (var row in _rows) row.Notify();
        _localizing = false;
        RefreshFilter(); UpdateButtons(); _ = LoadDetailsAsync();
    }
    public bool IsSearchFocused => SearchBox.IsKeyboardFocusWithin;
    public void FocusSearchBox() { SearchBox.Focus(); SearchBox.SelectAll(); }
    public void RefreshNow() => _ = LoadAsync();
    public void ShowForProcess(int pid)
    {
        _processFilter = pid; SearchBox.Clear(); StateFilter.SelectedIndex = 0; RefreshFilter();
    }
    private void Search_Changed(object sender, TextChangedEventArgs e)
    {
        if (SearchHint == null) return;
        SearchHint.Visibility = string.IsNullOrEmpty(SearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        ClearSearch.Visibility = string.IsNullOrEmpty(SearchBox.Text) ? Visibility.Collapsed : Visibility.Visible;
        RefreshFilter();
    }
    private void Filter_Changed(object sender, SelectionChangedEventArgs e) { if (!_localizing) RefreshFilter(); }
    private void ClearSearch_Click(object sender, RoutedEventArgs e) => SearchBox.Clear();
    private void ClearProcess_Click(object sender, RoutedEventArgs e) { _processFilter = null; RefreshFilter(); }
    private void RefreshFilter()
    {
        ClearProcessButton.Visibility = _processFilter.HasValue ? Visibility.Visible : Visibility.Collapsed;
        ClearProcessButton.Content = _processFilter.HasValue ? Strings.T("ServicesClearPid", _processFilter.Value) : string.Empty;
        if (ServicesGrid?.ItemsSource == null) return;
        CollectionViewSource.GetDefaultView(_rows).Refresh(); UpdateCount();
    }
    private void UpdateCount()
    {
        var count = ServicesGrid.Items.Count;
        CountText.Text = Strings.T("ServicesCount", count, _rows.Count);
        EmptyText.Visibility = _loadedOnce && count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }
    private void Selection_Changed(object sender, SelectionChangedEventArgs e) { UpdateButtons(); _ = LoadDetailsAsync(); }
    private void UpdateButtons()
    {
        if (StartButton == null) return;
        StartButton.IsEnabled = RowStartItem.IsEnabled = !_busy && Selected?.Entry.CanStart == true;
        StopButton.IsEnabled = RestartButton.IsEnabled = RowStopItem.IsEnabled = RowRestartItem.IsEnabled = !_busy && Selected?.Entry.CanStop == true;
        ProcessButton.IsEnabled = RowProcessItem.IsEnabled = Selected?.Entry.ProcessId > 0;
        SearchOnlineItem.IsEnabled = RowSearchItem.IsEnabled = Selected != null;
        if (Selected == null) RowMenu.IsOpen = false;
    }
    private async Task LoadDetailsAsync()
    {
        if (DetailTitle == null) return;
        var generation = ++_detailGeneration;
        var selected = Selected;
        DetailTitle.Text = selected?.DisplayName ?? Strings.T("ServicesSelect");
        DetailDescription.Text = selected?.Description ?? string.Empty;
        DetailText.Text = string.Empty;
        if (selected == null) return;
        DetailText.Text = Strings.T("ServicesLoading");
        try
        {
            var details = await Task.Run(() => _source.GetDetails(selected.Name));
            if (generation != _detailGeneration || _disposed) return;
            DetailText.Text = Strings.T("ServicesDetails", details.BinaryPath, details.Account,
                details.Dependencies.Count == 0 ? Strings.T("ServicesNone") : string.Join(", ", details.Dependencies),
                details.ActiveDependents.Count == 0 ? Strings.T("ServicesNone") : string.Join(", ", details.ActiveDependents));
            if (selected.Entry.ConfigurationError != 0) DetailDescription.Text = Strings.T("ServicesError", selected.Entry.ConfigurationError, new Win32Exception(selected.Entry.ConfigurationError).Message);
        }
        catch (Exception error) { if (generation == _detailGeneration) DetailText.Text = FormatError(error); }
    }
    private void Process_Click(object sender, RoutedEventArgs e) { if (Selected?.Entry.ProcessId is > 0 and var pid) ProcessRequested?.Invoke(pid); }
    private void ServicesGrid_ContextMenuOpening(object sender, ContextMenuEventArgs e) =>
        e.Handled = !PrepareRowMenu(e.OriginalSource as DependencyObject, e.CursorLeft < 0 && e.CursorTop < 0);
    internal bool PrepareRowMenu(DependencyObject? source, bool keyboard)
    {
        if (!keyboard)
        {
            if (source == null || ItemsControl.ContainerFromElement(ServicesGrid, source) is not DataGridRow { Item: WindowsServiceRow row } container)
                return false;
            ServicesGrid.SelectedItem = row;
            container.Focus();
        }
        UpdateButtons();
        return Selected != null;
    }
    private void More_Click(object sender, RoutedEventArgs e) => MenuButtonToggle.Toggle(MoreButton, MoreMenu, UpdateButtons);
    private void MoreMenu_Opened(object sender, RoutedEventArgs e) { MenuButtonToggle.MarkOpened(MoreMenu); UpdateButtons(); }
    private void MoreMenu_Closed(object sender, RoutedEventArgs e) => MenuButtonToggle.TrackDismissal(MoreMenu);
    private void OpenServices_Click(object sender, RoutedEventArgs e)
    {
        var system = Environment.GetFolderPath(Environment.SpecialFolder.System);
        var info = new ProcessStartInfo(System.IO.Path.Combine(system, "mmc.exe")) { UseShellExecute = true };
        info.ArgumentList.Add(System.IO.Path.Combine(system, "services.msc"));
        LaunchExternal(info);
    }
    private void SearchOnline_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } row) return;
        LaunchExternal(new ProcessStartInfo($"https://www.google.com/search?q={Uri.EscapeDataString(row.Name + " " + row.DisplayName)}") { UseShellExecute = true });
    }
    private void LaunchExternal(ProcessStartInfo info)
    {
        try { _launch(info); }
        catch (Exception error) { ShowError(error); }
    }
    private async void Action_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || Selected is not { } row || sender is not FrameworkElement { Tag: string tag } || !Enum.TryParse<ServiceAction>(tag, out var action)) return;
        if (action == ServiceAction.Start ? !row.Entry.CanStart : !row.Entry.CanStop) return;
        var actionLabel = Strings.T($"Services{action}");
        var confirm = new ConfirmDialog(actionLabel, Strings.T("ServicesConfirm", actionLabel, row.DisplayName, row.Name) + (action == ServiceAction.Start ? string.Empty : "\n" + Strings.T("ServicesDependentsNotice")),
            okText: actionLabel, cancelText: Strings.T("Cancel"), iconType: action == ServiceAction.Start ? ConfirmIconType.Info : ConfirmIconType.Warning) { Owner = Window.GetWindow(this) };
        if (ModalBackdrop.ShowModal(confirm) != true) return;
        _busy = true; UpdateButtons(); StatusText.Text = Strings.T("ServicesWorking", row.DisplayName);
        try
        {
            try { await new ServiceActionController(_source).ExecuteAsync(row.Name, action); }
            catch (Win32Exception error) when (error.NativeErrorCode == 5)
            {
                var elevate = new ConfirmDialog(Strings.T("ServicesElevation"), Strings.T("ServicesElevationMessage", row.DisplayName),
                    okText: Strings.T("ServicesElevate"), cancelText: Strings.T("Cancel"), iconType: ConfirmIconType.Warning) { Owner = Window.GetWindow(this) };
                if (ModalBackdrop.ShowModal(elevate) != true) { StatusText.Text = Strings.T("ServicesCancelled"); return; }
                await ServiceActionController.ExecuteElevatedAsync(row.Name, action);
            }
            StatusText.Text = Strings.T("ServicesCompleted", row.DisplayName);
        }
        catch (ServiceDependentsException error) { StatusText.Text = Strings.T("ServicesDependentsBlocked", string.Join(", ", error.Names)); }
        catch (TimeoutException) { StatusText.Text = Strings.T("ServicesTimeout"); }
        catch (Win32Exception error) when (error.NativeErrorCode == 1223) { StatusText.Text = Strings.T("ServicesCancelled"); }
        catch (Exception error) { ShowError(error); }
        finally { _busy = false; UpdateButtons(); await LoadAsync(); if (Selected?.Name == row.Name) await LoadDetailsAsync(); }
    }
    private void ShowError(Exception error) => StatusText.Text = FormatError(error);
    private static string FormatError(Exception error) => error is Win32Exception native
        ? Strings.T("ServicesError", native.NativeErrorCode, native.Message) : Strings.T("ServicesFailed", error.Message);
}
