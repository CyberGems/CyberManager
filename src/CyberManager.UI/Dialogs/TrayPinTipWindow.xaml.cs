using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using CyberManager.Common.I18n;

namespace CyberManager.UI.Dialogs;

public partial class TrayPinTipWindow : Window
{
    private const double EdgeMargin = 12;
    private readonly bool _automatic;
    private readonly Action<bool> _onMarkSeen;

    public TrayPinTipWindow(bool automatic, Action<bool> onMarkSeen)
    {
        _automatic = automatic;
        _onMarkSeen = onMarkSeen;
        InitializeComponent();
        DontShowCheck.Visibility = _automatic ? Visibility.Visible : Visibility.Collapsed;
        RefreshLanguage();
        SizeChanged += (_, _) => PositionBottomRight();
        KeyDown += OnKeyDown;
    }

    public void Present()
    {
        var workArea = SystemParameters.WorkArea;
        if (!IsVisible)
        {
            Opacity = 0;
            Left = Math.Max(workArea.Left + EdgeMargin, workArea.Right - EdgeMargin - Width);
            Top = Math.Max(workArea.Top + EdgeMargin, workArea.Bottom - EdgeMargin - 360);
            Show();
        }
        UpdateLayout();
        PositionBottomRight();
        Opacity = 1;
    }

    public void RefreshLanguage()
    {
        Title = Strings.T("TrayPinTitle");
        TitleText.Text = Strings.T("TrayPinTitle");
        BodyBeforeRun.Text = Strings.T("TrayPinBodyBefore");
        BodyAfterRun.Text = Strings.T("TrayPinBodyAfter");
        DontShowCheck.Content = Strings.T("TrayPinDontShow");
        GotItBtn.Content = Strings.T("TrayPinGotIt");
        OpenSettingsBtn.Content = Strings.T("TrayPinOpenSettings");
        AutomationProperties.SetName(CloseBtn, Strings.T("TrayPinClose"));
    }

    private void PositionBottomRight()
    {
        if (!IsVisible) return;
        var workArea = SystemParameters.WorkArea;
        Left = Math.Max(workArea.Left + EdgeMargin, workArea.Right - EdgeMargin - ActualWidth);
        Top = Math.Max(workArea.Top + EdgeMargin, workArea.Bottom - EdgeMargin - ActualHeight);
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Dismiss_Click(sender, e);
        }
    }

    private void Dismiss_Click(object sender, RoutedEventArgs e)
    {
        if (_automatic && DontShowCheck.IsChecked == true)
        {
            _onMarkSeen(true);
        }
        Close();
    }

    private void OpenSettings_Click(object sender, RoutedEventArgs e)
    {
        if (_automatic && DontShowCheck.IsChecked == true)
        {
            _onMarkSeen(true);
        }
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:taskbar") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Unable to open Windows taskbar settings: {ex}");
        }
        Close();
    }
}
