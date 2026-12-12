using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Xml.Linq;
using CyberManager.Common.Settings;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class ScaleSliderTests
{
    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task StyledSliderPreservesKeyboardStepsAndThumbTravel(AppTheme theme)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var directory = new DirectoryInfo(AppContext.BaseDirectory);
                while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "src/CyberManager.UI/App.xaml"))) directory = directory.Parent;
                Assert.NotNull(directory);
                XNamespace ns = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
                XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
                var source = XDocument.Load(Path.Combine(directory.FullName, "src/CyberManager.UI/App.xaml"));
                var style = source.Descendants(ns + "Style").Single(e => (string?)e.Attribute(x + "Key") == "SuiteScaleSlider");
                var xml = new XElement(ns + "ResourceDictionary", new XAttribute(XNamespace.Xmlns + "x", x), new XElement(style));
                var resources = (ResourceDictionary)XamlReader.Parse(xml.ToString());
                ThemeManager.FillResources(resources, theme, AccentTints.DefaultId);
                var slider = new Slider { Resources = resources, Style = (Style)resources["SuiteScaleSlider"],
                    Minimum = 11, Maximum = 17, Value = 13, Width = 105, SmallChange = 1, LargeChange = 1,
                    TickFrequency = 1, IsSnapToTickEnabled = true };
                slider.Measure(new Size(105, 26)); slider.Arrange(new Rect(0, 0, 105, 26)); slider.ApplyTemplate();
                var track = Assert.IsType<Track>(slider.Template.FindName("PART_Track", slider));
                Assert.Equal(13, track.Value);
                Slider.IncreaseSmall.Execute(null, slider);
                Assert.Equal(14, slider.Value);
                slider.Value = 11; slider.UpdateLayout();
                var left = track.Thumb.TranslatePoint(new Point(), slider).X;
                slider.Value = 17; slider.UpdateLayout();
                Assert.True(track.Thumb.TranslatePoint(new Point(), slider).X > left);
                Slider.IncreaseLarge.Execute(null, slider);
                Assert.Equal(17, slider.Value);
                completion.SetResult();
            }
            catch (Exception exception) { completion.SetException(exception); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }
}
