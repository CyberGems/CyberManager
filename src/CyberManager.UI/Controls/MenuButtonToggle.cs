using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace CyberManager.UI.Controls;

/// <summary>
/// Coordinates a button that opens a context menu from its Click. A ContextMenu dismisses
/// itself on the outside mouse-down that lands on its owner button, so by the time Click runs
/// the menu is already closed and a plain IsOpen check would reopen it. The dismissal is
/// remembered briefly, so that following click counts as a request to keep the menu closed.
/// </summary>
public static class MenuButtonToggle
{
    /// <summary>Window in which a dismissal and the click that caused it are the same gesture.</summary>
    internal static readonly TimeSpan ReopenGuard = TimeSpan.FromMilliseconds(400);

    private static readonly ConditionalWeakTable<ContextMenu, MenuState> States = new();

    private sealed class MenuState
    {
        public DateTime DismissedAtUtc = DateTime.MinValue;
    }

    /// <summary>
    /// Opens the menu below <paramref name="button"/>, or closes it when it is already open or
    /// was just dismissed by the press that also raised the button's Click.
    /// </summary>
    public static void Toggle(Button button, ContextMenu menu, Action? beforeOpen = null)
    {
        ArgumentNullException.ThrowIfNull(button);
        ArgumentNullException.ThrowIfNull(menu);

        var state = States.GetOrCreateValue(menu);
        if (menu.IsOpen || DateTime.UtcNow - state.DismissedAtUtc < ReopenGuard)
        {
            state.DismissedAtUtc = DateTime.MinValue;
            menu.IsOpen = false;
            return;
        }

        beforeOpen?.Invoke();
        menu.PlacementTarget = button;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    /// <summary>Clears the dismissal memory when the menu opens again for any reason.</summary>
    public static void MarkOpened(ContextMenu menu) =>
        States.GetOrCreateValue(menu).DismissedAtUtc = DateTime.MinValue;

    /// <summary>
    /// Records the dismissal when the menu closes while the pointer button is down, which is
    /// how WPF reports a press outside the popup. A menu closed by choosing an item leaves no
    /// memory, because that press was released inside the menu.
    /// </summary>
    public static void TrackDismissal(ContextMenu menu) =>
        TrackDismissal(menu, Mouse.LeftButton == MouseButtonState.Pressed);

    /// <summary>
    /// Testable core of <see cref="TrackDismissal(ContextMenu)"/>. The physical button state is
    /// not available in a headless run, so the caller states whether it was pressed.
    /// </summary>
    internal static void TrackDismissal(ContextMenu menu, bool pointerWasPressed)
    {
        if (!pointerWasPressed) return;
        States.GetOrCreateValue(menu).DismissedAtUtc = DateTime.UtcNow;
    }
}
