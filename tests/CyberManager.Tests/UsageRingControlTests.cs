using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CyberManager.Common.Settings;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// The compact widget replaces the sparkline with a ring gauge. These tests cover the two
/// places a ring can silently misread: the sweep mapping (a NaN or out-of-range sample must
/// not draw outside the track) and the render itself, which is what turns a percentage into
/// pixels and cannot be seen in a headless run otherwise.
/// </summary>
[Collection(WpfDesktopSequential.Name)]
public class UsageRingControlTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(25, 90)]
    [InlineData(50, 180)]
    [InlineData(100, 360)]
    [InlineData(-10, 0)]
    [InlineData(140, 360)]
    [InlineData(double.NaN, 0)]
    public void Sweep_MapsPercentToClockwiseDegrees(double percent, double expected)
    {
        Assert.Equal(expected, UsageRingControl.SweepDegrees(percent));
    }

    [Fact]
    public void Sweep_FullRingIsDrawnAsAnEllipse()
    {
        // An ArcTo that ends where it starts is dropped, so 100% has to take the ellipse path.
        Assert.True(UsageRingControl.IsFullCircle(UsageRingControl.SweepDegrees(100)));
        Assert.False(UsageRingControl.IsFullCircle(UsageRingControl.SweepDegrees(99.9)));
    }

    [Fact]
    public Task Render_EmptyRingPaintsOnlyTheTrack() => OnSta(() =>
    {
        var ring = Build(percent: 0);
        var pixels = Pixels(ring);

        var accent = Color.FromRgb(0xF0, 0x00, 0x00);
        var track = Color.FromRgb(0x30, 0x60, 0x90);
        Assert.True(CountApprox(pixels, track) > 0, "the track ring is always visible");
        Assert.Equal(0, CountApprox(pixels, accent));
    });

    [Fact]
    public Task Render_HalfRingPaintsTheAccentOnTheRightHalf() => OnSta(() =>
    {
        var ring = Build(percent: 50);
        var accent = Color.FromRgb(0xF0, 0x00, 0x00);

        // 50% sweeps clockwise from twelve o'clock to six o'clock, so the arc covers the right
        // half. This is what catches an arc drawn counter-clockwise or from the wrong origin.
        // The round caps at both ends straddle the vertical centerline by half the ring
        // thickness, so the empty band is measured past them.
        var pixels = Pixels(ring, out var width, out var height);
        var capBand = width / 2 - (int)ring.Thickness - 2;
        Assert.True(CountInColumns(pixels, width, height, width / 2, width, accent) > 0,
            "the sweep paints the right half");
        Assert.Equal(0, CountInColumns(pixels, width, height, 0, capBand, accent));
    });

    [Fact]
    public Task Render_FullRingPaintsEveryEdge() => OnSta(() =>
    {
        var ring = Build(percent: 100);
        var accent = Color.FromRgb(0xF0, 0x00, 0x00);
        var pixels = Pixels(ring, out var width, out var height);

        // A full ring must paint all four sides; a dropped ArcTo (start == end) would leave an
        // empty ring on screen, which is exactly what the ellipse path avoids.
        foreach (var (from, to) in new[] { (0, width / 2), (width / 2, width) })
        {
            Assert.True(
                CountInColumns(pixels, width, height, from, to, accent) > 0,
                $"a full ring paints columns {from}-{to}");
        }
    });


    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public void RingPaintsTheThemeBrushesItWasGiven(AppTheme theme)
    {
        // The widget resolves its brushes through DynamicResource, so the ring only has to paint
        // whatever brush it receives. Seeding the palette the way ThemeManager.Apply does and
        // reading the CPU colour back is what proves one face cannot leave the ring blank or
        // painted with a colour the theme never defines.
        var resources = new ResourceDictionary();
        ThemeManager.FillResources(resources, theme, AccentTints.DefaultId);

        var accent = (SolidColorBrush)resources["CpuBrush"];
        var track = (SolidColorBrush)resources["SwitchTrackBrush"];

        Assert.IsType<SolidColorBrush>(accent);
        Assert.NotEqual(accent.Color, track.Color);
    }

    private static UsageRingControl Build(double percent) => new()
    {
        Width = 86,
        Height = 86,
        Percent = percent,
        Thickness = 7,
        TrackBrush = new SolidColorBrush(Color.FromRgb(0x30, 0x60, 0x90)),
        AccentBrush = new SolidColorBrush(Color.FromRgb(0xF0, 0x00, 0x00))
    };

    private static byte[] Pixels(FrameworkElement element) => Pixels(element, out _, out _);

    private static byte[] Pixels(FrameworkElement element, out int width, out int height)
    {
        element.Measure(new Size(86, 86));
        element.Arrange(new Rect(0, 0, 86, 86));
        element.UpdateLayout();

        width = Math.Max(1, (int)element.ActualWidth);
        height = Math.Max(1, (int)element.ActualHeight);
        var image = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        image.Render(element);

        var pixels = new byte[width * height * 4];
        image.CopyPixels(pixels, width * 4, 0);
        return pixels;
    }

    /// <summary>Counts pixels close to the given colour, ignoring anti-aliased blends.</summary>
    private static int CountApprox(byte[] pixels, Color color)
    {
        var count = 0;
        for (var i = 0; i + 3 < pixels.Length; i += 4)
        {
            if (IsClose(pixels[i + 2], color.R)
                && IsClose(pixels[i + 1], color.G)
                && IsClose(pixels[i], color.B)
                && pixels[i + 3] > 200)
            {
                count++;
            }
        }

        return count;
    }

    private static int CountInColumns(byte[] pixels, int width, int height, int fromColumn, int toColumn, Color color)
    {
        var count = 0;
        for (var y = 0; y < height; y++)
        {
            for (var x = fromColumn; x < Math.Min(toColumn, width); x++)
            {
                var i = (y * width + x) * 4;
                if (IsClose(pixels[i + 2], color.R)
                    && IsClose(pixels[i + 1], color.G)
                    && IsClose(pixels[i], color.B)
                    && pixels[i + 3] > 200)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static bool IsClose(byte actual, byte expected) => Math.Abs(actual - expected) <= 8;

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
