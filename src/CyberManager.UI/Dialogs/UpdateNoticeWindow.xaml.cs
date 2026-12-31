using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using CyberManager.Common.I18n;
using CyberManager.UI.Services;

namespace CyberManager.UI.Dialogs;

internal enum UpdatePhase { Available, Downloading, Ready }

public partial class UpdateNoticeWindow : Window
{
    // Window inset from the work area; the card sits another 20 DIPs inside from the shadow buffer.
    private const double EdgeMargin = 8;
    private Rect _workArea;
    private UpdateCheckResult? _release;
    private UpdatePhase _phase;
    private UpdateDownloadProgress _progress;
    private bool _cancelling;
    private string? _error;

    internal event Action? OpenReleaseRequested;
    internal event Action? SkipRequested;
    internal event Action? CancelDownloadRequested;
    internal event Func<Task>? PrimaryRequested;

    public UpdateNoticeWindow()
    {
        InitializeComponent();
        SizeChanged += (_, _) => PositionAtMonitorEdge();
    }

    [DllImport("user32.dll")]
    private static extern bool EnableWindow(IntPtr hwnd, bool enabled);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    /// <summary>Keep this independent notice usable above About without taking its focus.</summary>
    internal void EnsureAboveAbout()
    {
        if (!IsVisible) return;
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        // ShowDialog disables existing thread windows, including an already-open notice.
        // Re-enable only the notice; About's owner remains modal and disabled.
        EnableWindow(hwnd, true);
        const uint noMoveNoSizeNoActivate = 0x0002 | 0x0001 | 0x0010;
        if (!SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, noMoveNoSizeNoActivate))
            Debug.WriteLine($"Could not raise the update notice above About: {Marshal.GetLastWin32Error()}");
    }

    internal void Present(Rect workArea, bool activate)
    {
        _workArea = workArea;
        // The window includes a 40 DIP transparent shadow buffer around the 480 DIP card.
        Width = Math.Min(480 + 40, Math.Max(1, workArea.Width - 2 * EdgeMargin));
        MaxHeight = Math.Max(1, workArea.Height - 2 * EdgeMargin);
        // Keep the card compact on short screens: the release notes scroll inside
        // their own box instead of stretching the window over the whole desktop.
        NotesScroll.MaxHeight = Math.Max(72, Math.Min(360, MaxHeight - 270));
        if (!IsVisible)
        {
            Opacity = 0;
            Left = workArea.Left + EdgeMargin;
            Top = workArea.Top + EdgeMargin;
            Show();
        }
        UpdateLayout();
        PositionAtMonitorEdge();
        Opacity = 1;
        if (activate)
        {
            Activate();
            LaterButton.Focus();
        }
    }

    private void PositionAtMonitorEdge()
    {
        if (!IsVisible || _workArea.IsEmpty) return;
        Left = Math.Max(_workArea.Left + EdgeMargin, _workArea.Right - EdgeMargin - ActualWidth);
        Top = Math.Max(_workArea.Top + EdgeMargin, _workArea.Bottom - EdgeMargin - ActualHeight);
    }

    internal void Render(UpdateCheckResult release, UpdatePhase phase, UpdateDownloadProgress progress,
        bool cancelling, string? error)
    {
        _release = release;
        _phase = phase;
        _progress = progress;
        _cancelling = cancelling;
        _error = error;
        RefreshLocalization();
    }

    internal void RefreshLocalization()
    {
        if (_release is not { } release) return;
        bool available = _phase == UpdatePhase.Available;
        bool downloading = _phase == UpdatePhase.Downloading;
        var stageTitle = Strings.T(_phase switch
        {
            UpdatePhase.Downloading => _cancelling ? "UpdateCancelling" : "UpdateDownloadingTitle",
            UpdatePhase.Ready => "UpdateReady",
            _ => "UpdateAvailableTitle"
        });
        StageTitle.Text = stageTitle;
        // This is a standalone topmost window with no titlebar, so the window title
        // and the header wordmark are what identify it as CyberManager in the task
        // switcher and to screen readers.
        Title = $"CyberManager · {stageTitle}";
        var installed = UpdateService.GetCurrentVersionLabel();
        InstalledVersionText.Text = installed;
        var installedLabel = Strings.T("InstalledVersion", installed);
        AutomationProperties.SetName(InstalledVersionText, installedLabel);
        InstalledBadge.ToolTip = installedLabel;
        LatestVersionText.Text = release.LatestVersionLabel;
        var availableLabel = Strings.T("AvailableVersion", release.LatestVersionLabel);
        AutomationProperties.SetName(LatestVersionText, availableLabel);
        LatestBadge.ToolTip = availableLabel;
        VersionDateText.Text = release.PublishedAt is { } published
            ? $"· {published.ToLocalTime().ToString("d", CultureInfo.CurrentCulture)}" : "";

        NotesTitle.Text = Strings.T("UpdateHighlights");
        AutomationProperties.SetName(NotesScroll, NotesTitle.Text);
        var notes = ReleaseNotes.Highlights(release.ReleaseNotes, Strings.Current);
        NotesList.ItemsSource = notes;
        NotesUnavailable.Text = Strings.T("UpdateNotesUnavailable");
        NotesUnavailable.Visibility = VisibleWhen(notes.Length == 0);
        ErrorText.Text = _error is null ? "" : Strings.T(_error);
        ErrorText.Visibility = VisibleWhen(_error is not null);

        GitHubButton.Content = Strings.T("UpdateViewGitHub");
        GitHubButton.Visibility = VisibleWhen(available);
        SkipButton.Content = Strings.T("UpdateSkipVersion");
        SkipButton.Visibility = VisibleWhen(available);
        LaterButtonText.Text = Strings.T(downloading ? "UpdateDownloadBackground" : "Later");
        CancelButton.Content = Strings.T("UpdateCancelDownload");
        CancelButton.Visibility = VisibleWhen(downloading);
        CancelButton.IsEnabled = !_cancelling;
        PrimaryButtonText.Text = Strings.T(available ? "UpdateNow" :
            string.Equals(Path.GetExtension(release.AssetName), ".zip", StringComparison.OrdinalIgnoreCase)
                ? "UpdateOpenDownloadFolder" : "UpdateRestart");
        PrimaryButton.Visibility = VisibleWhen(!downloading);
        var dismiss = Strings.T(downloading ? "UpdateDownloadBackground" : "Close");
        DismissButton.ToolTip = dismiss;
        AutomationProperties.SetName(DismissButton, dismiss);
        DownloadPanel.Visibility = VisibleWhen(downloading);
        if (downloading) RenderProgress(_progress);
    }

    internal void RenderProgress(UpdateDownloadProgress progress)
    {
        _progress = progress;
        var label = Strings.T("UpdateDownloadProgress");
        var downloaded = $"{progress.Downloaded / 1_000_000d:0.0} MB";
        var total = progress.Total is > 0 ? $" / {progress.Total.Value / 1_000_000d:0.0} MB" : "";
        ProgressText.Text = $"{label}   {downloaded}{total}";
        AutomationProperties.SetName(DownloadProgressBar, label);
        DownloadProgressBar.IsIndeterminate = progress.Total is not > 0;
        DownloadProgressBar.Value = progress.Total is > 0
            ? Math.Min(100, 100d * progress.Downloaded / progress.Total.Value)
            : 0;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key != Key.Escape) return;
        e.Handled = true;
        Close();
    }

    private void GitHub_Click(object sender, RoutedEventArgs e) => OpenReleaseRequested?.Invoke();
    private void Skip_Click(object sender, RoutedEventArgs e) => SkipRequested?.Invoke();
    private void Cancel_Click(object sender, RoutedEventArgs e) => CancelDownloadRequested?.Invoke();
    private void Dismiss_Click(object sender, RoutedEventArgs e) => Close();

    private async void Primary_Click(object sender, RoutedEventArgs e)
    {
        if (PrimaryRequested is { } action) await action();
    }

    private static Visibility VisibleWhen(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
}
