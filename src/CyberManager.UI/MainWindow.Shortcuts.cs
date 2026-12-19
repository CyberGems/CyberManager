using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CyberManager.UI.Dialogs;
using CyberManager.UI.Services;

namespace CyberManager.UI;

public partial class MainWindow
{
    private KeyboardShortcutsWindow? _keyboardShortcutsWindow;

    /// <summary>
    /// Opens the keyboard shortcuts sheet over the shared modal backdrop. The
    /// More menu closes first: its items unmount, so focus falls back to the
    /// persistent titlebar trigger and comes back there when the sheet closes.
    /// </summary>
    internal void ShowKeyboardShortcutsDialog()
    {
        if (_keyboardShortcutsWindow is not null)
        {
            _keyboardShortcutsWindow.Activate();
            return;
        }

        var fallback = _isCompactMode ? CompactView.MoreButton : MoreBtn;
        var restore = Keyboard.FocusedElement as UIElement;
        if (MoreOptionsMenu?.IsKeyboardFocusWithin == true || restore is null)
        {
            restore = fallback;
        }
        if (MoreOptionsMenu?.IsOpen == true) MoreOptionsMenu.IsOpen = false;

        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();

        var dialog = new KeyboardShortcutsWindow(App.Settings) { Owner = this };
        _keyboardShortcutsWindow = dialog;
        try
        {
            ModalBackdrop.ShowModal(dialog, dismissOnOutsideClick: true);
        }
        finally
        {
            _keyboardShortcutsWindow = null;
            if (restore is FrameworkElement { IsLoaded: true, IsVisible: true }) Keyboard.Focus(restore);
            else if (fallback.IsVisible) fallback.Focus();
        }
    }

    private void MoreKeyboardShortcuts_Click(object sender, RoutedEventArgs e) => ShowKeyboardShortcutsDialog();

    private void OpenKeyboardShortcutsFromTray()
    {
        ShowFromTray();
        ShowKeyboardShortcutsDialog();
    }
}
