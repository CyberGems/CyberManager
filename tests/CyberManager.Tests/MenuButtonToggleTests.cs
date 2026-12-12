using System.Windows;
using System.Windows.Controls;
using CyberManager.UI.Controls;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// The More button hands the widget's context menu to WPF on demand. The dismissal memory is
/// what stops a second press from closing and instantly reopening it, so these tests exercise
/// the state machine directly instead of driving real mouse input.
/// </summary>
[Collection(WpfDesktopSequential.Name)]
public class MenuButtonToggleTests
{
    [Fact]
    public Task Toggle_OpensBelowTheButtonAndRunsTheBeforeOpenHook() => OnSta(() =>
    {
        var (window, button, menu) = Build();
        try
        {
            var opened = 0;
            MenuButtonToggle.Toggle(button, menu, () => opened++);

            Assert.True(menu.IsOpen);
            Assert.Same(button, menu.PlacementTarget);
            Assert.Equal(System.Windows.Controls.Primitives.PlacementMode.Bottom, menu.Placement);
            Assert.Equal(1, opened);
        }
        finally
        {
            menu.IsOpen = false;
            window.Close();
        }
    });

    [Fact]
    public Task Toggle_SecondPressClosesAnOpenMenu() => OnSta(() =>
    {
        var (window, button, menu) = Build();
        try
        {
            MenuButtonToggle.Toggle(button, menu);
            Assert.True(menu.IsOpen);

            MenuButtonToggle.Toggle(button, menu);
            Assert.False(menu.IsOpen);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Toggle_RightAfterAnOutsidePressDismissal_LeavesTheMenuClosed() => OnSta(() =>
    {
        var (window, button, menu) = Build();
        try
        {
            // What WPF does when the pointer is pressed on the owner button: close first, then
            // Click runs. Without the guard the click would reopen the menu immediately.
            MenuButtonToggle.Toggle(button, menu);
            menu.IsOpen = false;
            MenuButtonToggle.TrackDismissal(menu, pointerWasPressed: true);

            MenuButtonToggle.Toggle(button, menu);

            Assert.False(menu.IsOpen, "the press that dismissed the menu must not reopen it");
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task Toggle_AfterAMenuClosedByPickingAnItem_StillOpens() => OnSta(() =>
    {
        var (window, button, menu) = Build();
        try
        {
            // Choosing an item releases the button inside the menu, so no dismissal is stored
            // and the next press must open the menu again.
            MenuButtonToggle.Toggle(button, menu);
            menu.IsOpen = false;
            MenuButtonToggle.TrackDismissal(menu, pointerWasPressed: false);

            MenuButtonToggle.Toggle(button, menu);

            Assert.True(menu.IsOpen);
        }
        finally
        {
            menu.IsOpen = false;
            window.Close();
        }
    });

    [Fact]
    public Task MarkOpened_ClearsADismissalSoTheNextPressOpens() => OnSta(() =>
    {
        var (window, button, menu) = Build();
        try
        {
            MenuButtonToggle.Toggle(button, menu);
            menu.IsOpen = false;
            MenuButtonToggle.TrackDismissal(menu, pointerWasPressed: true);

            // Opening through any other route (the MenuOpened event) forgets the dismissal.
            MenuButtonToggle.MarkOpened(menu);

            MenuButtonToggle.Toggle(button, menu);

            Assert.True(menu.IsOpen);
        }
        finally
        {
            menu.IsOpen = false;
            window.Close();
        }
    });

    private static (Window Window, Button Button, ContextMenu Menu) Build()
    {
        // This test drives dismissal explicitly; native capture belongs to the integration tests.
        var menu = new ContextMenu { StaysOpen = true };
        menu.Items.Add(new MenuItem { Header = "Item" });
        var button = new Button { Content = "More" };
        var window = new Window
        {
            Left = -10000,
            Top = -10000,
            Width = 240,
            Height = 160,
            ShowInTaskbar = false,
            ShowActivated = false,
            Content = button
        };
        window.Show();
        return (window, button, menu);
    }

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                action();
                completion.SetResult();
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
