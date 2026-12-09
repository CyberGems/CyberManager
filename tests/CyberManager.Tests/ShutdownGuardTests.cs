using CyberManager.UI;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// Quitting from the tray cancels and disposes the lifetime CTS while a process action
/// may still be in flight. The guard that wraps every async void action handler must
/// swallow the resulting cancellation and disposal only while the window is closing, and
/// let anything else surface instead of hiding a real bug.
/// </summary>
public class ShutdownGuardTests
{
    [Fact]
    public async Task Guard_SwallowsCancellationAndDisposalWhileClosing()
    {
        await MainWindow.GuardActionAsync(() => ThrowAsync(new OperationCanceledException()), isClosed: true);
        await MainWindow.GuardActionAsync(() => ThrowAsync(new ObjectDisposedException("lifetimeCts")), isClosed: true);
    }

    [Fact]
    public async Task Guard_LetsTheSameExceptionsSurfaceOutsideShutdown()
    {
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => MainWindow.GuardActionAsync(() => ThrowAsync(new OperationCanceledException()), isClosed: false));
        await Assert.ThrowsAsync<ObjectDisposedException>(
            () => MainWindow.GuardActionAsync(() => ThrowAsync(new ObjectDisposedException("lifetimeCts")), isClosed: false));
    }

    [Fact]
    public async Task Guard_PassesSuccessAndUnrelatedFailuresThrough()
    {
        await MainWindow.GuardActionAsync(() => Task.CompletedTask, isClosed: true);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => MainWindow.GuardActionAsync(() => ThrowAsync(new InvalidOperationException()), isClosed: true));
    }

    private static async Task ThrowAsync(Exception exception)
    {
        await Task.Yield();
        throw exception;
    }
}