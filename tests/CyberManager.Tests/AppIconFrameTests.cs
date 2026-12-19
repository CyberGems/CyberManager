using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// Windows paints the taskbar button from the small frames of CyberManager.ico
/// (32 and 48 px at common DPI scales). Downscaling the 1024 px master alone
/// shrinks its teal border below one pixel, so those frames looked dim and
/// broken next to the tray icon. scripts/generate-app-icon.ps1 keeps a solid
/// teal ring on every small frame; these tests fail if a regenerated icon
/// loses it.
/// </summary>
public class AppIconFrameTests
{
    private static readonly int[] SmallSizes = { 16, 20, 24, 32, 40, 48, 64 };

    private static string IconPath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            var candidate = Path.Combine(directory.FullName, "src", "CyberManager.UI", "Assets", "CyberManager.ico");
            if (File.Exists(candidate)) return candidate;
            directory = directory.Parent;
        }
        throw new FileNotFoundException("Could not find src/CyberManager.UI/Assets/CyberManager.ico above the test output directory.");
    }

    private static IconBitmapDecoder LoadIcon()
    {
        using var stream = File.OpenRead(IconPath());
        return new IconBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
    }

    private static byte[] ReadBgra(BitmapSource frame)
    {
        var converted = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
        var stride = converted.PixelWidth * 4;
        var pixels = new byte[stride * converted.PixelHeight];
        converted.CopyPixels(pixels, stride, 0);
        return pixels;
    }

    private static (int B, int G, int R, int A) Pixel(byte[] pixels, int size, int x, int y)
    {
        var index = (y * size + x) * 4;
        return (pixels[index], pixels[index + 1], pixels[index + 2], pixels[index + 3]);
    }

    [Fact]
    public void TheIconShipsEveryTaskbarFrameAndTheLargeOne()
    {
        var decoder = LoadIcon();
        var sizes = decoder.Frames.Select(frame => frame.PixelWidth).OrderBy(size => size).ToArray();
        foreach (var size in SmallSizes) Assert.Contains(size, sizes);
        Assert.Contains(256, sizes);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(24)]
    [InlineData(32)]
    [InlineData(40)]
    [InlineData(48)]
    [InlineData(64)]
    public void EverySmallFrameKeepsAnOpaqueTealOutlineOnAllSides(int size)
    {
        var decoder = LoadIcon();
        var frame = decoder.Frames.Single(candidate => candidate.PixelWidth == size);
        Assert.Equal(size, frame.PixelHeight);
        var pixels = ReadBgra(frame);

        var mid = size / 2;
        var edges = new (string Name, int X, int Y)[]
        {
            ("top", mid, 0),
            ("left", 0, mid),
            ("right", size - 1, mid),
            ("bottom", mid, size - 1),
        };
        foreach (var (name, x, y) in edges)
        {
            var (b, g, r, a) = Pixel(pixels, size, x, y);
            Assert.True(a == 255, $"{size}px {name}: outline is not opaque (alpha {a})");
            Assert.True(r < 90 && g >= 120 && g <= 200 && b >= 140 && b <= 220,
                $"{size}px {name}: outline is not the teal border (rgb {r},{g},{b})");
        }

        // The ring stays one pixel wide: the window body starts right behind it.
        var (bodyB, bodyG, bodyR, bodyA) = Pixel(pixels, size, 2, size - 3);
        Assert.True(bodyA == 255 && bodyR < 60 && bodyG < 110 && bodyB < 110,
            $"{size}px body: expected the dark window interior behind the border (rgba {bodyR},{bodyG},{bodyB},{bodyA})");
    }
}
