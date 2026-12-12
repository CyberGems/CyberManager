using System.Windows;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// The modal backdrop is a borderless owned veil over the owner window: it must
/// cover the owner exactly, never activate or take clicks, and stay below the
/// dialog it belongs to (non-topmost, owned by the same owner).
/// </summary>
[Collection(WpfDesktopSequential.Name)]
public class ModalBackdropTests
{
    [Fact]
    public void CreateBackdrop_CoversTheOwnerWithoutActivatingOrHitTesting()
    {
        var result = RunOnSta(() =>
        {
            var owner = new Window { Left = -10000, Top = -10000, Width = 640, Height = 420 };
            owner.Show();
            try
            {
            var backdrop = ModalBackdrop.CreateBackdrop(owner);

            Assert.Equal(owner, backdrop.Owner);
            Assert.Equal(owner.Left, backdrop.Left);
            Assert.Equal(owner.Top, backdrop.Top);
            Assert.Equal(owner.Width, backdrop.Width);
            Assert.Equal(owner.Height, backdrop.Height);
            Assert.Equal(WindowStyle.None, backdrop.WindowStyle);
            Assert.True(backdrop.AllowsTransparency);
            Assert.False(backdrop.ShowActivated);
            Assert.False(backdrop.Topmost);
            Assert.False(backdrop.ShowInTaskbar);
            Assert.False(backdrop.IsHitTestVisible);
            }
            finally
            {
                owner.Close();
            }
        });
        Assert.True(result);
    }

    private static bool RunOnSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join(TimeSpan.FromSeconds(30));
        if (failure is not null) throw failure;
        return true;
    }
}
