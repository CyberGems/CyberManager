using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Xml.Linq;
using CyberManager.Common.Settings;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class PerformanceTabStyleTests
{
    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task SelectionUsesTheThemeFillAndAnIndependentIndicator(AppTheme theme)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var directory = new DirectoryInfo(AppContext.BaseDirectory);
                while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "src/CyberManager.UI/Views/PerformanceView.xaml"))) directory = directory.Parent;
                Assert.NotNull(directory);
                XNamespace ns = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
                XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
                var document = XDocument.Load(Path.Combine(directory.FullName, "src/CyberManager.UI/Views/PerformanceView.xaml"));
                var style = document.Descendants(ns + "Style").Single(e => (string?)e.Attribute(x + "Key") == "SubTabNavButton");
                var dictionary = new XElement(ns + "ResourceDictionary", new XAttribute(XNamespace.Xmlns + "x", x),
                    new XElement(ns + "Style", new XAttribute(x + "Key", "SuiteFocusVisual"), new XAttribute("TargetType", "Control")), new XElement(style));
                var resources = (ResourceDictionary)XamlReader.Parse(dictionary.ToString());
                ThemeManager.FillResources(resources, theme, AccentTints.DefaultId);
                var button = new RadioButton { Resources = resources, Style = (Style)resources["SubTabNavButton"], Content = "CPU" };
                button.Measure(new Size(150, 40)); button.Arrange(new Rect(0, 0, 150, 40)); button.ApplyTemplate();
                var frame = Assert.IsType<Border>(button.Template.FindName("Bd", button));
                var indicator = Assert.IsType<Border>(button.Template.FindName("ActiveIndicator", button));
                Assert.Equal(0, indicator.Opacity);
                var idle = Assert.IsType<SolidColorBrush>(frame.Background).Color;
                button.IsChecked = true;
                Assert.Equal(Assert.IsType<SolidColorBrush>(resources["AccentDeepBrush"]).Color, Assert.IsType<SolidColorBrush>(frame.Background).Color);
                Assert.Equal(Assert.IsType<SolidColorBrush>(resources["AccentDeepFgBrush"]).Color, Assert.IsType<SolidColorBrush>(button.Foreground).Color);
                Assert.NotEqual(idle, Assert.IsType<SolidColorBrush>(frame.Background).Color);
                Assert.Equal(1, indicator.Opacity);
                button.IsChecked = false;
                Assert.Equal(0, indicator.Opacity);
                Assert.Equal(idle, Assert.IsType<SolidColorBrush>(frame.Background).Color);
                completion.SetResult();
            }
            catch (Exception exception) { completion.SetException(exception); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }
}
