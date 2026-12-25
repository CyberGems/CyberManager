using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CyberManager.Common.I18n;
using CyberManager.UI.Services;

namespace CyberManager.UI.Views;

/// <summary>
/// About content hosted in the modal About window.
/// Identity and description, update checking, the sister-app row and the
/// external-links footer all live here.
/// </summary>
public partial class AboutView : UserControl
{
    private string _gitHubStarStatusKey = "GitHubStar";
    private const string RepoUrl = "https://github.com/CyberGems/CyberManager";
    private const string WebsiteUrl = "https://cybergems.org";
    private const string WikiUrl = "https://github.com/CyberGems/CyberManager/wiki";
    private const string DonateUrl = "https://github.com/CyberGems/CyberManager#%EF%B8%8F-donate";

    private const double SuiteIdleOpacity = 0.7;

    private enum InlineUpdateState
    {
        None,
        Checking,
        UpToDate,
        UpdateAvailable,
        CheckError
    }

    private bool _checkingForUpdates;
    private InlineUpdateState _inlineState;
    private UpdateCheckResult? _lastUpdateCheck;
    private bool _suiteBuilt;
    private DispatcherTimer? _diagTipTimer;

    private Window? OwnerWindow => Window.GetWindow(this);

    public AboutView()
    {
        InitializeComponent();
    }

    public event RoutedEventHandler? CloseRequested;

    private void CloseButton_Click(object sender, RoutedEventArgs e) => CloseRequested?.Invoke(this, e);

    public void Activate()
    {
        LoadContent();
    }

    public void Deactivate()
    {
        _diagTipTimer?.Stop();
    }

    private void LoadContent()
    {
        RefreshLocalization();
        EnsureSuiteApps();
    }

    public void RefreshLocalization()
    {
        var currentVerLabel = UpdateService.GetCurrentVersionLabel();
        AboutVersionText.Text = $"{Strings.T("Version")} {currentVerLabel}";
        AboutDescriptionText.Text = Strings.T("Description");
        UpdatesSectionLbl.Text = Strings.T("UpdatesAndMaintenance");
        CheckUpdateDescLbl.Text = Strings.T("CheckUpdatesDesc");
        RefreshUpdateStatus();
        AboutFooterCopyright.Text = Strings.T("Copyright");
        AboutFooterCopyright.ToolTip = Strings.T("Website");
        // Icon-only buttons need an accessible name of their own: a tooltip is
        // hover help for sighted pointer users, not a name a screen reader reads.
        AboutFooterWebsiteBtn.ToolTip = Strings.T("Website");
        System.Windows.Automation.AutomationProperties.SetName(AboutFooterWebsiteBtn, Strings.T("Website"));
        AboutFooterDocsBtn.ToolTip = Strings.T("OnlineDocs");
        System.Windows.Automation.AutomationProperties.SetName(AboutFooterDocsBtn, Strings.T("OnlineDocs"));
        AboutFooterGithubBtn.ToolTip = Strings.T("GitHub");
        System.Windows.Automation.AutomationProperties.SetName(AboutFooterGithubBtn, Strings.T("GitHub"));
        AboutFooterStarBtn.ToolTip = Strings.T(_gitHubStarStatusKey);
        System.Windows.Automation.AutomationProperties.SetName(AboutFooterStarBtn, Strings.T(_gitHubStarStatusKey));
        AboutFooterIssuesBtn.ToolTip = Strings.T("Issues");
        System.Windows.Automation.AutomationProperties.SetName(AboutFooterIssuesBtn, Strings.T("Issues"));
        AboutFooterReleasesBtn.ToolTip = Strings.T("OpenReleases");
        System.Windows.Automation.AutomationProperties.SetName(AboutFooterReleasesBtn, Strings.T("OpenReleases"));
        AboutFooterDonateBtn.ToolTip = Strings.T("DonateProject");
        System.Windows.Automation.AutomationProperties.SetName(AboutFooterDonateBtn, Strings.T("DonateProject"));
        AboutFooterDiagBtn.ToolTip = Strings.T("DiagnosticInfo");
        System.Windows.Automation.AutomationProperties.SetName(AboutFooterDiagBtn, Strings.T("DiagnosticInfo"));
        SuiteSectionLbl.Text = Strings.T("MoreAppsFromCyberGems");
        SuiteMoreBtn.Content = Strings.T("SeeMore");
        SuiteMoreBtn.ToolTip = Strings.T("VisitCyberGems");
        System.Windows.Automation.AutomationProperties.SetName(SuiteMoreBtn, Strings.T("SeeMore"));
        RefreshSuiteTooltips();
        ApplySuiteVisibility();
    }

    /// <summary>
    /// Runs the update check as if the About button had been clicked. The menu rows open About
    /// and call this once it has loaded, so the result lands in the inline status.
    /// </summary>
    public void CheckUpdatesNow()
    {
        if (_checkingForUpdates) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (!_checkingForUpdates)
                UpdateCheckButton_Click(UpdateBtn, new RoutedEventArgs());
        });
    }

    private async void UpdateCheckButton_Click(object sender, RoutedEventArgs e)
    {
        if (_checkingForUpdates || OwnerWindow?.Owner is not MainWindow main) return;
        _checkingForUpdates = true;
        RefreshUpdateStatus();
        try
        {
            _lastUpdateCheck = await main.CheckForUpdateAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Could not check for updates from About: {ex}");
            _lastUpdateCheck = new UpdateCheckResult(UpdateService.GetCurrentVersion(), null, "", "", null, null,
                null, null, false, "UpdateCheckFailed");
        }
        finally
        {
            _checkingForUpdates = false;
            RefreshUpdateStatus();
        }
    }

    private void RefreshUpdateStatus()
    {
        UpdateBtn.IsEnabled = !_checkingForUpdates;
        UpdateBtn.Content = _checkingForUpdates ? Strings.T("CheckingUpdates") : Strings.T("CheckUpdates");
        _inlineState = _checkingForUpdates ? InlineUpdateState.Checking
            : _lastUpdateCheck is null ? InlineUpdateState.None
            : _lastUpdateCheck.IsUpdateAvailable ? InlineUpdateState.UpdateAvailable
            : _lastUpdateCheck is { StatusKey: "UpToDate" } ? InlineUpdateState.UpToDate
            : InlineUpdateState.CheckError;
        RenderInlineUpdateState();
    }

    private void RenderInlineUpdateState()
    {
        if (_inlineState == InlineUpdateState.None)
        {
            UpdateStatusBanner.Visibility = Visibility.Collapsed;
            return;
        }

        UpdateStatusBanner.Visibility = Visibility.Visible;

        switch (_inlineState)
        {
            case InlineUpdateState.Checking:
                SetBannerStyle("CardSecondaryBrush", "BorderBrush", "SelectionBgBrush", "BorderBrush", "AccentBrush", "TextBrush",
                    "M 4 4 V 9 H 9 M 20 20 V 15 H 15 M 20 9 A 9 9 0 0 0 5.64 5.64 L 4 9 M 4 15 A 9 9 0 0 0 18.36 18.36 L 20 15");
                UpdateStatusTitle.Text = Strings.T("CheckingUpdates");
                SetDetail(null);
                break;

            case InlineUpdateState.UpToDate:
                // The success face mirrors CyberWall: a green panel with a check tile and the
                // headline in the success ink, so the result reads at a glance.
                SetBannerStyle("SuccessSoftBrush", "SuccessBorderBrush", "CardBrush", "SuccessBorderBrush", "SuccessBrush", "SuccessBrush",
                    "M 5 13 L 10 18 L 19 7");
                UpdateStatusTitle.Text = Strings.T("UpToDateHeadline");
                SetDetail(Strings.T("UpToDate", _lastUpdateCheck?.LatestVersionLabel ?? UpdateService.GetCurrentVersionLabel()));
                break;

            case InlineUpdateState.UpdateAvailable:
                SetBannerStyle("SelectionBgBrush", "AccentBrush", "CardBrush", "AccentBrush", "AccentBrush", "AccentBrush",
                    "M 12 4 V 15 M 7 10 L 12 15 L 17 10 M 5 20 H 19");
                UpdateStatusTitle.Text = Strings.T("UpdateAvailable", _lastUpdateCheck?.LatestVersionLabel ?? "");
                SetDetail(null);
                break;

            case InlineUpdateState.CheckError:
                SetBannerStyle("WarningSoftBrush", "WarningBorderBrush", "CardBrush", "WarningBorderBrush", "WarningBrush", "WarningBrush",
                    "M 12 3 L 22 20 H 2 Z M 12 10 V 14 M 12 17 V 17.5");
                UpdateStatusTitle.Text = _lastUpdateCheck?.StatusMessage ?? Strings.T("UpdateCheckFailed");
                SetDetail(null);
                break;
        }
    }

    private void SetBannerStyle(
        string bannerBgKey,
        string bannerBorderKey,
        string iconBoxBgKey,
        string iconBoxBorderKey,
        string iconStrokeKey,
        string titleFgKey,
        string pathData)
    {
        UpdateStatusBanner.SetResourceReference(Border.BackgroundProperty, bannerBgKey);
        UpdateStatusBanner.SetResourceReference(Border.BorderBrushProperty, bannerBorderKey);
        UpdateStatusIconBox.SetResourceReference(Border.BackgroundProperty, iconBoxBgKey);
        UpdateStatusIconBox.SetResourceReference(Border.BorderBrushProperty, iconBoxBorderKey);
        UpdateStatusIconPath.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, iconStrokeKey);
        UpdateStatusTitle.SetResourceReference(TextBlock.ForegroundProperty, titleFgKey);
        UpdateStatusIconPath.Data = Geometry.Parse(pathData);
    }

    private void SetDetail(string? text)
    {
        UpdateStatusDetail.Text = text ?? "";
        UpdateStatusDetail.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void SuiteMoreBtn_Click(object sender, RoutedEventArgs e) => OpenUrl(WebsiteUrl);

    public void ApplySuiteVisibility()
    {
        SuiteSection.Visibility = App.Settings.ShowSuiteRecommendations
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void EnsureSuiteApps()
    {
        if (_suiteBuilt)
        {
            RefreshSuiteTooltips();
            return;
        }

        _suiteBuilt = true;
        SuiteAppsHost.Children.Clear();
        if (FindResource("SuiteAppButton") is not Style style)
            return;

        foreach (var app in SuiteCatalog.Pick(5))
        {
            BitmapImage bitmap;
            try
            {
                bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri($"pack://application:,,,/Assets/Suite/{app.Slug}.png", UriKind.Absolute);
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                bitmap.Freeze();
            }
            catch
            {
                continue;
            }

            var image = new System.Windows.Controls.Image
            {
                Width = 28,
                Height = 28,
                Stretch = Stretch.Uniform,
                Opacity = SuiteIdleOpacity,
                IsHitTestVisible = false,
                Source = bitmap
            };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);

            var button = new System.Windows.Controls.Button
            {
                Style = style,
                Content = image,
                Tag = app
            };
            System.Windows.Automation.AutomationProperties.SetName(button, app.Name);
            button.ToolTip = SuiteTooltip(app);
            button.MouseEnter += (_, _) => FadeSuiteIcon(image, 1);
            button.MouseLeave += (_, _) => FadeSuiteIcon(image, SuiteIdleOpacity);
            button.Click += (_, _) => OpenUrl(app.Site);
            SuiteAppsHost.Children.Add(button);
        }
    }

    private void RefreshSuiteTooltips()
    {
        foreach (var child in SuiteAppsHost.Children)
        {
            if (child is System.Windows.Controls.Button button && button.Tag is SuiteApp app)
                button.ToolTip = SuiteTooltip(app);
        }
    }

    private static string SuiteTooltip(SuiteApp app)
    {
        return $"{app.Name}: {app.PitchFor(Strings.Current)}";
    }

    private static void FadeSuiteIcon(System.Windows.Controls.Image image, double to)
    {
        if (!SystemParameters.ClientAreaAnimation)
        {
            image.BeginAnimation(OpacityProperty, null);
            image.Opacity = to;
            return;
        }

        image.BeginAnimation(OpacityProperty, new DoubleAnimation
        {
            To = to,
            Duration = TimeSpan.FromMilliseconds(140),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        });
    }

    private void AboutFooterWebsite_Click(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        OpenUrl(WebsiteUrl);
    }

    // Keyboard parity for the clickable copyright line: Enter/Space opens the
    // website exactly like the mouse click does.
    private void AboutFooterCopyright_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Space)) return;
        OpenUrl(WebsiteUrl);
        e.Handled = true;
    }

    private void AboutFooterWebsiteBtn_Click(object sender, RoutedEventArgs e) => OpenUrl(WebsiteUrl);

    private void AboutFooterDocs_Click(object sender, RoutedEventArgs e) => OpenUrl(WikiUrl);

    private async void AboutFooterStar_Click(object sender, RoutedEventArgs e)
    {
        AboutFooterStarBtn.IsEnabled = false;
        _gitHubStarStatusKey = "GitHubStarBusy";
        AboutFooterStarBtn.ToolTip = Strings.T(_gitHubStarStatusKey);
        var result = await GitHubStarService.StarAsync();
        _gitHubStarStatusKey = $"GitHubStar{result}";
        var label = Strings.T(_gitHubStarStatusKey);
        AboutFooterStarBtn.ToolTip = label;
        System.Windows.Automation.AutomationProperties.SetName(AboutFooterStarBtn, label);
        if (result == GitHubStarResult.Starred && AboutFooterStarBtn.Content is System.Windows.Controls.Viewbox viewbox
            && viewbox.Child is System.Windows.Shapes.Path icon)
        {
            icon.SetBinding(System.Windows.Shapes.Shape.FillProperty,
                new System.Windows.Data.Binding("Foreground") { Source = AboutFooterStarBtn });
        }
        AboutFooterStarBtn.IsEnabled = result != GitHubStarResult.Starred;
    }

    private void AboutFooterGithub_Click(object sender, RoutedEventArgs e) => OpenUrl(RepoUrl);

    private void AboutFooterIssues_Click(object sender, RoutedEventArgs e) => OpenUrl($"{RepoUrl}/issues");

    private void AboutFooterReleases_Click(object sender, RoutedEventArgs e) => OpenUrl($"{RepoUrl}/releases");

    private void AboutFooterDonate_Click(object sender, RoutedEventArgs e) => OpenUrl(DonateUrl);

    private void AboutFooterDiag_Click(object sender, RoutedEventArgs e)
    {
        if (!DiagnosticReport.TryCopy(OwnerWindow))
        {
            return;
        }

        AboutFooterDiagBtn.ToolTip = Strings.T("DiagnosticInfoCopied");
        _diagTipTimer?.Stop();
        _diagTipTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.2) };
        _diagTipTimer.Tick += (_, _) =>
        {
            _diagTipTimer?.Stop();
            AboutFooterDiagBtn.ToolTip = Strings.T("DiagnosticInfo");
        };
        _diagTipTimer.Start();
    }

    private static void OpenUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch { }
    }
}
