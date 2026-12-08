namespace CyberManager.UI.Services;

/// <summary>
/// Decides when a pinned window should be pushed back to the head of the topmost band.
///
/// Two cases move it: the style itself was lost, or a foreign topmost window has been covering
/// it for longer than the grace period. A foreign overlay that disappears quickly (a
/// notification, a capture tool, another app's tray menu) does not trigger a move, and neither
/// does a healthy window with nothing above it. Kept apart from the window and the timer so the
/// timing rule can be tested without a real desktop.
/// </summary>
internal sealed class ForeignCoverPolicy
{
    private readonly TimeSpan _grace;
    private DateTime? _coveredSince;

    public ForeignCoverPolicy(TimeSpan grace) => _grace = grace;

    /// <summary>
    /// Records this observation and returns whether the window should be reasserted.
    /// </summary>
    /// <param name="lostBand">The window no longer has WS_EX_TOPMOST.</param>
    /// <param name="coveredByForeignTopmost">A topmost window from another process covers it.</param>
    /// <param name="now">Current time, passed in so tests control the clock.</param>
    public bool ShouldReassert(bool lostBand, bool coveredByForeignTopmost, DateTime now)
    {
        if (lostBand)
        {
            _coveredSince = null;
            return true;
        }

        if (!coveredByForeignTopmost)
        {
            _coveredSince = null;
            return false;
        }

        _coveredSince ??= now;
        if (now - _coveredSince.Value < _grace)
        {
            return false;
        }

        // The cover survived the grace period, so it is not a transient overlay. Reset the clock
        // so a cover that somehow persists does not make the guard reassert on every tick.
        _coveredSince = null;
        return true;
    }
}
