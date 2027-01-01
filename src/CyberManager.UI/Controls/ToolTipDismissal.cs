using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CyberManager.UI.Controls;

/// <summary>
/// Closes a tooltip as soon as the pointer leaves its activation target. WPF's own safe area
/// includes the tooltip rectangle, so moving the pointer off a graph or a compact header onto
/// the tooltip below keeps it open; watching the owner's MouseLeave closes it immediately even
/// when the pointer is over the tooltip itself. The handler is global so every tooltip in the
/// app (metric cards, compact headers, widget rings/bars and process cells) follows the same rule.
/// </summary>
public static class ToolTipDismissal
{
    private static bool _installed;
    private static readonly ConditionalWeakTable<ToolTip, Subscription> Subscriptions = new();

    /// <summary>
    /// Registers the class handler that covers every ToolTip. Call once before creating windows;
    /// idempotent so capture hosts and metric tooltip factories can also ensure it is active.
    /// </summary>
    public static void InstallGlobalHandler()
    {
        if (_installed) return;
        _installed = true;
        EventManager.RegisterClassHandler(
            typeof(ToolTip),
            ToolTip.OpenedEvent,
            new RoutedEventHandler(OnToolTipOpened),
            handledEventsToo: true);
    }

    private static void OnToolTipOpened(object sender, RoutedEventArgs e)
    {
        if (sender is not ToolTip toolTip) return;
        // PopupControlService coerces PlacementTarget to the element that owns the tooltip,
        // including service-owned ToolTips created from plain string or bound content.
        if (toolTip.PlacementTarget is not UIElement owner) return;
        Subscriptions.GetValue(toolTip, static tip => new Subscription(tip)).Attach(owner);
    }

    private sealed class Subscription
    {
        private readonly ToolTip _toolTip;
        private UIElement? _owner;
        private MouseEventHandler? _leaveHandler;

        public Subscription(ToolTip toolTip)
        {
            _toolTip = toolTip;
            toolTip.Closed += OnClosed;
        }

        public void Attach(UIElement owner)
        {
            if (ReferenceEquals(_owner, owner)) return;
            Detach();
            _owner = owner;
            _leaveHandler = OnOwnerMouseLeave;
            owner.MouseLeave += _leaveHandler;
        }

        private void OnOwnerMouseLeave(object sender, MouseEventArgs e)
        {
            if (_toolTip.IsOpen) _toolTip.IsOpen = false;
        }

        private void OnClosed(object sender, RoutedEventArgs e) => Detach();

        private void Detach()
        {
            if (_owner is not null && _leaveHandler is not null)
                _owner.MouseLeave -= _leaveHandler;
            _owner = null;
            _leaveHandler = null;
        }
    }
}
