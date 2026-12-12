using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CyberManager.Common.Settings;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// The tray switch is the shared suite pill, so its colours must come from the theme palette:
/// the theme's switch track while off and the theme accent while on, with a white thumb on every
/// face. These tests seed the palette the way <c>ThemeManager.Apply</c> does, then apply the real
/// template, which is what screenshots cannot protect in CI.
/// </summary>
[Collection(WpfDesktopSequential.Name)]
public class MenuSwitchThemeTests
{
    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public void SwitchTrackAndAccent_ResolveFromEveryTheme(AppTheme theme)
    {
        var resources = new ResourceDictionary();
        ThemeManager.FillResources(resources, theme, AccentTints.DefaultId);

        var track = (SolidColorBrush)resources["SwitchTrackBrush"];
        var accent = (SolidColorBrush)resources["AccentBrush"];

        // A switch needs a real distinction between off and on in every face, including the
        // light one where a pale track on a pale card would otherwise vanish.
        Assert.NotEqual(track.Color, accent.Color);
        Assert.True(Contrast(track.Color, accent.Color) > 1.15,
            $"{theme}: off and on tracks are too close ({Contrast(track.Color, accent.Color):F2}:1)");
    }

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task SwitchTemplate_BindsThoseBrushesThroughItsTriggers(AppTheme theme) => OnSta(() =>
    {
        var resources = new ResourceDictionary();
        ThemeManager.FillResources(resources, theme, AccentTints.DefaultId);

        // Pull the shipped switch style out of App.xaml instead of rebuilding it here.
        var styles = AppXamlStyles.LoadStyles("SuiteToggleSwitch");
        styles.MergedDictionaries.Add(resources);
        var host = new Window
        {
            Left = -10000,
            Top = -10000,
            Width = 160,
            Height = 100,
            ShowInTaskbar = false,
            Resources = styles
        };

        try
        {
            var toggle = new CheckBox { Style = (Style)styles["SuiteToggleSwitch"] };
            host.Content = toggle;
            host.Show();

            var off = ReadColors(toggle);
            toggle.IsChecked = true;
            host.UpdateLayout();
            var on = ReadColors(toggle);

            Assert.Equal(((SolidColorBrush)resources["SwitchTrackBrush"]).Color, off.Track);
            Assert.Equal(((SolidColorBrush)resources["AccentBrush"]).Color, on.Track);
            Assert.Equal(Colors.White, off.Thumb);
            Assert.Equal(Colors.White, on.Thumb);
        }
        finally
        {
            host.Close();
        }
    });

    private static (Color Track, Color Thumb) ReadColors(CheckBox toggle)
    {
        toggle.ApplyTemplate();
        var template = toggle.Template ?? throw new InvalidOperationException("switch has no template");

        var track = template.FindName("Track", toggle) as Border
                    ?? throw new InvalidOperationException("Track missing from the switch template");
        var thumb = template.FindName("Thumb", toggle) as Grid
                    ?? throw new InvalidOperationException("Thumb missing from the switch template");

        var trackColor = (track.Background as SolidColorBrush)?.Color
                         ?? throw new InvalidOperationException("track has no solid background");
        var ellipse = thumb.Children.OfType<System.Windows.Shapes.Ellipse>().First();
        var thumbColor = (ellipse.Fill as SolidColorBrush)?.Color
                         ?? throw new InvalidOperationException("thumb has no solid fill");

        return (trackColor, thumbColor);
    }

    private static double Contrast(Color a, Color b)
    {
        static double Luminance(Color c)
        {
            static double Channel(byte v)
            {
                var s = v / 255.0;
                return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
            }
            return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
        }

        var la = Luminance(a);
        var lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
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

    /// <summary>Loads the named styles from the shipped App.xaml, with no Application needed.</summary>
    private static class AppXamlStyles
    {
        public static ResourceDictionary LoadStyles(params string[] keys)
        {
            var path = FindRepositoryFile(Path.Combine("src", "CyberManager.UI", "App.xaml"));
            var document = System.Xml.Linq.XDocument.Load(path);
            System.Xml.Linq.XNamespace presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
            System.Xml.Linq.XNamespace xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

            var wanted = new HashSet<string>(keys);
            var styles = document.Descendants(presentation + "Style")
                .Where(style => wanted.Contains((string?)style.Attribute(xaml + "Key") ?? string.Empty))
                .ToList();
            Assert.Equal(keys.Length, styles.Count);

            var wrapper = new System.Xml.Linq.XDocument(
                new System.Xml.Linq.XElement(
                    presentation + "ResourceDictionary",
                    new System.Xml.Linq.XAttribute(System.Xml.Linq.XNamespace.Xmlns + "x", xaml),
                    new System.Xml.Linq.XAttribute(System.Xml.Linq.XNamespace.Xmlns + "controls", "clr-namespace:CyberManager.UI.Controls;assembly=CyberManager"),
                    styles.Select(style => new System.Xml.Linq.XElement(style))));

            return (ResourceDictionary)System.Windows.Markup.XamlReader.Parse(wrapper.ToString());
        }

        private static string FindRepositoryFile(string relativePath)
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null)
            {
                var candidate = Path.Combine(directory.FullName, relativePath);
                if (File.Exists(candidate)) return candidate;
                directory = directory.Parent;
            }

            throw new FileNotFoundException($"Could not locate {relativePath} from the test output folder.");
        }
    }
}
