using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using CyberManager.Common.I18n;

namespace CyberManager.UI.Controls;

/// <summary>
/// Branded loading overlay for the process list. Both the full and the compact view host an
/// instance, so the two modes share one visual and one visibility flag instead of each deciding
/// on its own when the list is ready.
/// </summary>
public partial class ProcessLoaderOverlay : UserControl
{
    private readonly Storyboard _animation;
    private Window? _window;
    private bool _running;

    public ProcessLoaderOverlay()
    {
        InitializeComponent();
        _animation = (Storyboard)Resources["LoaderAnimation"];
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        IsVisibleChanged += (_, _) => UpdateAnimationState();
        RefreshLocalization();
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (_window is not null) _window.StateChanged -= OnWindowStateChanged;
        _window = Window.GetWindow(this);
        if (_window is not null) _window.StateChanged += OnWindowStateChanged;
        UpdateAnimationState();
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        RemoveAnimation();
        if (_window is not null) _window.StateChanged -= OnWindowStateChanged;
        _window = null;
    }

    private void OnWindowStateChanged(object? sender, EventArgs args) => UpdateAnimationState();

    private void UpdateAnimationState()
    {
        if (IsLoaded && IsVisible && SystemParameters.ClientAreaAnimation &&
            _window is { IsVisible: true, WindowState: not WindowState.Minimized })
        {
            if (_running) return;
            _animation.Begin(this, HandoffBehavior.SnapshotAndReplace, isControllable: true);
            _running = true;
        }
        else RemoveAnimation();
    }

    private void RemoveAnimation()
    {
        if (!_running) return;
        // Remove, rather than pause/stop: hidden loaders must not retain animation clocks.
        _animation.Remove(this);
        _running = false;
    }

    /// <summary>
    /// Re-reads the localized title and subtitle. The overlay lives inside the list panels, so
    /// the windows hosting it forward their language changes here.
    /// </summary>
    public void RefreshLocalization()
    {
        LoaderTitle.Text = Strings.T("CollectingProcesses");
        LoaderSub.Text = Strings.T("InitializingNtEngine");
    }
}
