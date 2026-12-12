using System.Windows;
using System.Windows.Controls;
using CyberManager.UI.Controls;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// The widget fades the swapped layout in after a mode change. The helper is exercised directly
/// because the window it belongs to needs the running application; what matters here is that the
/// fade really moves opacity toward opaque, and that a user who disabled Windows animations gets
/// a fully visible panel instead of a stuck translucent one.
/// </summary>
[Collection(WpfDesktopSequential.Name)]
public class LayoutChangeFlashTests
{
    [Fact]
    public void Fade_StartsTranslucentAndEndsOpaque()
    {
        var fade = LayoutChangeFlash.CreateFade();

        Assert.Equal(LayoutChangeFlash.StartOpacity, (double)fade.From!);
        Assert.Equal(1, (double)fade.To!);
        Assert.True(LayoutChangeFlash.StartOpacity > 0 && LayoutChangeFlash.StartOpacity < 1,
            "the start must be visible but clearly dimmer than the end");
    }

    [Fact]
    public void Fade_IsShortEnoughNotToDelayTheNextClick()
    {
        var fade = LayoutChangeFlash.CreateFade();

        Assert.Equal(LayoutChangeFlash.Duration, fade.Duration.TimeSpan);
        Assert.True(LayoutChangeFlash.Duration <= TimeSpan.FromMilliseconds(400),
            "a layout confirmation must not feel like a loading state");
    }

    [Fact]
    public Task Play_WithAnimationsDisabled_LeavesThePanelFullyVisible() => OnSta(() =>
    {
        var panel = new StackPanel { Opacity = LayoutChangeFlash.StartOpacity };

        LayoutChangeFlash.Play(panel, animationsEnabled: false);

        Assert.Equal(1, panel.Opacity);
    });

    [Fact]
    public Task Play_WithAnimationsDisabled_CancelsAnActiveFade() => OnSta(() =>
    {
        var panel = new StackPanel();
        panel.BeginAnimation(UIElement.OpacityProperty,
            new System.Windows.Media.Animation.DoubleAnimation(0.3, 0.3, TimeSpan.FromSeconds(10)));

        LayoutChangeFlash.Play(panel, animationsEnabled: false);

        Assert.False(panel.HasAnimatedProperties);
        Assert.Equal(1, panel.Opacity);
    });

    [Fact]
    public void Fade_ReleasesOpacityAfterCompletion()
    {
        Assert.Equal(System.Windows.Media.Animation.FillBehavior.Stop,
            LayoutChangeFlash.CreateFade().FillBehavior);
    }

    [Fact]
    public Task Play_WithAnimationsEnabled_HandsOpacityToAnAnimation() => OnSta(() =>
    {
        // What the helper must guarantee is that the fade takes over the property; the values
        // it drives are covered by the CreateFade tests. Sampling a live animation in a parallel
        // run is a race (the clock may already have finished), which is what this checks instead.
        var panel = new StackPanel();
        var window = new Window
        {
            Left = -10000,
            Top = -10000,
            Width = 200,
            Height = 120,
            ShowInTaskbar = false,
            ShowActivated = false,
            Content = panel
        };

        try
        {
            window.Show();
            window.UpdateLayout();

            LayoutChangeFlash.Play(panel, animationsEnabled: true);

            // HasAnimatedProperties is the public signal that an animation now owns the value,
            // which is what the helper promises. Reading the live opacity instead raced the
            // animation clock under a loaded parallel run.
            Assert.True(panel.HasAnimatedProperties, "the fade should own the opacity property");
        }
        finally
        {
            window.Close();
        }
    });

    /// <summary>
    /// Pumps the dispatcher until <paramref name="condition"/> holds, so the assertion does not
    /// depend on how fast the test thread happens to run.
    /// </summary>
    private static bool WaitFor(Func<bool> condition, TimeSpan timeout)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!condition())
        {
            if (clock.Elapsed > timeout) return false;

            var frame = new System.Windows.Threading.DispatcherFrame();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.Background,
                new Action(() => frame.Continue = false));
            System.Windows.Threading.Dispatcher.PushFrame(frame);
            Thread.Sleep(10);
        }

        return true;
    }

    [Fact]
    public Task Play_RejectsAMissingTarget() => OnSta(() =>
    {
        Assert.Throws<ArgumentNullException>(() => LayoutChangeFlash.Play(null!, animationsEnabled: true));
    });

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
