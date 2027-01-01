using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using CyberManager.Common.I18n;

namespace CyberManager.UI.Controls;

/// <summary>
/// Owns the floating resource alert window and its auto-dismiss timer. Kept separate from the
/// main window so the hover pause, dismissal and click-through lifecycle can be driven directly
/// without waiting on real CPU, RAM or disk thresholds.
/// </summary>
internal sealed class ResourceAlertPresenter
{
    /// <summary>Time an alert stays on screen when the pointer is not resting over it.</summary>
    internal static readonly TimeSpan DefaultDismissDelay = TimeSpan.FromSeconds(10);

    internal const double EdgeMargin = 18;

    private readonly TimeSpan _dismissDelay;
    private readonly DispatcherTimer _dismissTimer;
    private Window? _window;
    private ResourceAlertNotificationView? _view;

    internal ResourceAlertPresenter(TimeSpan? dismissDelay = null)
    {
        _dismissDelay = dismissDelay is { } delay && delay > TimeSpan.Zero ? delay : DefaultDismissDelay;
        _dismissTimer = new DispatcherTimer { Interval = _dismissDelay };
        _dismissTimer.Tick += (_, _) => Close();
    }

    internal Window? Window => _window;
    internal ResourceAlertNotificationView? View => _view;
    internal TimeSpan DismissDelay => _dismissDelay;
    internal bool IsDismissTimerRunning => _dismissTimer.IsEnabled;

    internal void Show(List<ResourceAlertMessage> messages)
    {
        if (messages.Count == 0) return;
        EnsureWindow();
        if (_window is null || _view is null) return;

        _view.RefreshLocalization();
        foreach (var message in messages)
        {
            var card = _view.AddAlert(message);
            card.Invoked += (_, _) =>
            {
                Close();
                message.Open();
            };
        }

        // New alerts restart the dismissal window; a pointer resting on the notification keeps
        // it open until the pointer leaves.
        _dismissTimer.Stop();
        if (!_window.IsMouseOver) _dismissTimer.Start();
    }

    internal void Close()
    {
        _dismissTimer.Stop();
        _window?.Close();
    }

    internal void Dispose() => Close();

    private void EnsureWindow()
    {
        if (_window is not null) return;

        var view = new ResourceAlertNotificationView
        {
            MaxListHeight = Math.Max(120, SystemParameters.WorkArea.Height / 2 - 96)
        };
        var window = new Window
        {
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize,
            ShowActivated = false,
            ShowInTaskbar = false,
            Topmost = true,
            Width = 412,
            MaxHeight = SystemParameters.WorkArea.Height / 2,
            SizeToContent = SizeToContent.Height,
            Content = view,
            Title = Strings.T("ResourceAlerts")
        };
        view.DismissRequested += (_, _) => Close();
        window.Closed += (_, _) =>
        {
            _dismissTimer.Stop();
            _window = null;
            _view = null;
        };
        window.MouseEnter += (_, _) => _dismissTimer.Stop();
        window.MouseLeave += (_, _) => _dismissTimer.Start();
        window.SizeChanged += (_, _) =>
        {
            // The view keeps ShadowMargin around the card for its drop shadow; compensate
            // so the visible card itself sits EdgeMargin from the work-area corner.
            window.Left = SystemParameters.WorkArea.Right - window.ActualWidth - EdgeMargin
                + ResourceAlertNotificationView.ShadowMargin;
            window.Top = SystemParameters.WorkArea.Bottom - window.ActualHeight - EdgeMargin
                + ResourceAlertNotificationView.ShadowMargin;
        };
        _window = window;
        _view = view;
        window.Show();
        window.BeginAnimation(Window.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
    }
}
