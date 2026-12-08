using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// The guard used to move a pinned window only when the style was gone, so a foreign topmost
/// window created later stayed above the widget until it was hidden and shown again. These tests
/// pin the new timing rule: a lost style moves immediately, a transient cover does not, and a
/// cover that survives the grace period does.
/// </summary>
public class ForeignCoverPolicyTests
{
    private static readonly TimeSpan Grace = TimeSpan.FromSeconds(4);
    private static readonly DateTime Start = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void LostBand_ReassertsImmediately()
    {
        var policy = new ForeignCoverPolicy(Grace);

        Assert.True(policy.ShouldReassert(lostBand: true, coveredByForeignTopmost: false, now: Start));
    }

    [Fact]
    public void NoCover_DoesNothing()
    {
        var policy = new ForeignCoverPolicy(Grace);

        Assert.False(policy.ShouldReassert(lostBand: false, coveredByForeignTopmost: false, now: Start));
        Assert.False(policy.ShouldReassert(lostBand: false, coveredByForeignTopmost: false, now: Start.AddHours(3)));
    }

    [Fact]
    public void TransientCover_DoesNotReassertInsideTheGracePeriod()
    {
        var policy = new ForeignCoverPolicy(Grace);

        Assert.False(policy.ShouldReassert(false, true, Start));
        Assert.False(policy.ShouldReassert(false, true, Start.AddSeconds(2)));
        Assert.False(policy.ShouldReassert(false, true, Start.AddSeconds(3.9)));
    }

    [Fact]
    public void CoverThatOutlivesTheGrace_ReassertsOnce()
    {
        var policy = new ForeignCoverPolicy(Grace);

        Assert.False(policy.ShouldReassert(false, true, Start));
        Assert.True(policy.ShouldReassert(false, true, Start.AddSeconds(4)));
    }

    [Fact]
    public void CoverThatClears_ResetsTheClock()
    {
        var policy = new ForeignCoverPolicy(Grace);

        Assert.False(policy.ShouldReassert(false, true, Start));
        Assert.False(policy.ShouldReassert(false, false, Start.AddSeconds(2)));
        // A new cover starts its own grace period instead of inheriting the old one.
        Assert.False(policy.ShouldReassert(false, true, Start.AddSeconds(3)));
        Assert.False(policy.ShouldReassert(false, true, Start.AddSeconds(6.9)));
        Assert.True(policy.ShouldReassert(false, true, Start.AddSeconds(7)));
    }

    [Fact]
    public void PersistentCover_DoesNotReassertOnEveryTick()
    {
        var policy = new ForeignCoverPolicy(Grace);

        Assert.False(policy.ShouldReassert(false, true, Start));
        Assert.True(policy.ShouldReassert(false, true, Start.AddSeconds(4)));
        // The reassert did not clear the cover in this simulation; the next tick waits again
        // instead of hammering SetWindowPos every 2 s.
        Assert.False(policy.ShouldReassert(false, true, Start.AddSeconds(6)));
    }

    [Fact]
    public void LostBand_ClearsAnActiveCoverCountdown()
    {
        var policy = new ForeignCoverPolicy(Grace);

        Assert.False(policy.ShouldReassert(false, true, Start));
        Assert.True(policy.ShouldReassert(true, false, Start.AddSeconds(1)));
        // After the style is restored, the next cover starts from zero rather than firing at once.
        Assert.False(policy.ShouldReassert(false, true, Start.AddSeconds(2)));
    }
}
