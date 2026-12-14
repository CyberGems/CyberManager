using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using CyberManager.UI.Controls;
using CyberManager.Common.Settings;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class ProcessLoaderAnimationTests
{
    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task HiddenAndMinimizedLoaderReleasesAllAnimationClocks(AppTheme theme) => OnSta(() =>
    {
        var view = new ProcessLoaderOverlay { Visibility = Visibility.Collapsed };
        ThemeManager.FillResources(view.Resources, theme, AccentTints.DefaultId);
        var window = Host(view);
        try
        {
            window.Show(); window.UpdateLayout(); Drain();
            AssertAnimations(view, expected: false);
            view.Visibility = Visibility.Visible;
            window.UpdateLayout(); Drain();
            AssertAnimations(view, SystemParameters.ClientAreaAnimation);
            view.Visibility = Visibility.Collapsed; Drain();
            AssertAnimations(view, expected: false);
            view.Visibility = Visibility.Visible; Drain();
            window.WindowState = WindowState.Minimized; Drain();
            AssertAnimations(view, expected: false);
            window.WindowState = WindowState.Normal; Drain();
            AssertAnimations(view, SystemParameters.ClientAreaAnimation);
            window.Hide(); Drain();
            AssertAnimations(view, expected: false);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task UnloadedLoaderReleasesClocksAndCanStartAgain() => OnSta(() =>
    {
        var view = new ProcessLoaderOverlay();
        var window = Host(view);
        try
        {
            window.Show(); window.UpdateLayout(); Drain();
            AssertAnimations(view, SystemParameters.ClientAreaAnimation);
            window.Content = null; Drain();
            AssertAnimations(view, expected: false);
            window.Content = view; window.UpdateLayout(); Drain();
            AssertAnimations(view, SystemParameters.ClientAreaAnimation);
        }
        finally { window.Close(); }
        Drain();
        AssertAnimations(view, expected: false);
    });

    private static Window Host(ProcessLoaderOverlay view) => new()
    {
        Content = view, Width = 400, Height = 300, Left = -10000, Top = -10000,
        ShowInTaskbar = false, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual
    };

    private static void AssertAnimations(ProcessLoaderOverlay view, bool expected)
    {
        bool[] states =
        [
            ((Animatable)view.FindName("LoaderPulseScale")).HasAnimatedProperties,
            ((Animatable)view.FindName("LoaderRingRotate")).HasAnimatedProperties,
            ((Animatable)view.FindName("LoaderBarTrans")).HasAnimatedProperties,
            ((UIElement)view.FindName("LoaderPulse")).HasAnimatedProperties,
            ((UIElement)view.FindName("LoaderDots")).HasAnimatedProperties
        ];
        Assert.All(states, actual => Assert.Equal(expected, actual));
    }

    private static void Drain()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception error) { completion.SetException(error); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
