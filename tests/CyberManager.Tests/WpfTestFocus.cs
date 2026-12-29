using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;

namespace CyberManager.Tests;

/// <summary>
/// Focus and activation helpers for native WPF tests. Activating an off-screen window is
/// posted through the dispatcher; focusing the control before that settles can drop the
/// keyboard focus or the selection the test just requested.
/// </summary>
internal static class WpfTestFocus
{
    internal static void Activate(Window window, bool runIdle = true, int timeoutMs = 3000)
    {
        var clock = Stopwatch.StartNew();
        while (!window.IsActive)
        {
            window.Activate();
            Pump(DispatcherPriority.Background);
            if (window.IsActive) break;
            if (clock.ElapsedMilliseconds > timeoutMs)
                throw new TimeoutException($"Window did not become active within {timeoutMs} ms.");
            Thread.Sleep(10);
        }

        if (runIdle) Drain();
        else Pump(DispatcherPriority.Background);
    }

    internal static void WaitUntil(Func<bool> condition, string description, int timeoutMs = 3000)
    {
        var clock = Stopwatch.StartNew();
        while (!condition())
        {
            if (clock.ElapsedMilliseconds > timeoutMs)
                throw new TimeoutException($"{description} did not happen within {timeoutMs} ms.");
            Drain();
            Thread.Sleep(10);
        }
    }

    internal static void Drain() =>
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private static void Pump(DispatcherPriority priority)
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(priority, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
}
