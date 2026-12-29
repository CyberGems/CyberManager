using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// Guards for the accessibility, tooltip and converter findings from the
/// 2026-12-28 audit: titlebar buttons keep localized accessible names, the compact
/// search field does not repeat its visible placeholder as a tooltip, and every
/// converter degrades to Binding.DoNothing instead of throwing on ConvertBack.
/// </summary>
public class AccessibilityAuditTests
{
    private static readonly string[] MainToolbarControls =
        ["WidgetToggleBtn", "HeavyFilterToggle", "GroupToggleBtn", "SystemFilterToggleBtn"];

    private static readonly string[] CompactToolbarControls =
        ["WidgetToggleButton", "HeavyFilterToggle", "GroupToggleButton", "SystemFilterToggleButton"];

    private static string RepoRoot =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    private static string ReadUiFile(string relativePath) =>
        File.ReadAllText(Path.Combine(RepoRoot, "src", "CyberManager.UI", relativePath));

    [Fact]
    public void SystemInfoTitleButtonsExposeLocalizedAccessibleNames()
    {
        var xaml = ReadUiFile(Path.Combine("Dialogs", "SystemInfoWindow.xaml"));
        foreach (var key in new[] { "Minimize", "Maximize", "Close" })
        {
            Assert.Contains($"AutomationProperties.Name=\"{{Binding [{key}], Source={{x:Static i18n:Loc.Instance}}}}\"", xaml);
        }
    }

    [Fact]
    public void ToolbarControlsNoLongerStartWithEmptyNameOrTooltipPlaceholders()
    {
        var main = ReadUiFile("MainWindow.xaml");
        var compact = ReadUiFile(Path.Combine("Controls", "CompactProcessView.xaml"));
        Assert.DoesNotContain("ToolTip=\"\"", main);
        Assert.DoesNotContain("ToolTip=\"\"", compact);
        foreach (var name in MainToolbarControls)
        {
            var tag = Regex.Match(main, $"<(?:Button|ToggleButton)\\b[^>]*x:Name=\"{name}\"[^>]*>");
            Assert.True(tag.Success, $"{name} tag not found in MainWindow.xaml");
            Assert.DoesNotContain("AutomationProperties.Name=\"\"", tag.Value);
            Assert.DoesNotContain("ToolTip=\"\"", tag.Value);
        }
        foreach (var name in CompactToolbarControls)
        {
            var tag = Regex.Match(compact, $"<(?:Button|ToggleButton)\\b[^>]*x:Name=\"{name}\"[^>]*>");
            Assert.True(tag.Success, $"{name} tag not found in CompactProcessView.xaml");
            Assert.DoesNotContain("AutomationProperties.Name=\"\"", tag.Value);
            Assert.DoesNotContain("ToolTip=\"\"", tag.Value);
        }

        var mainSource = ReadUiFile("MainWindow.xaml.cs");
        Assert.Contains("AutomationProperties.SetName(WidgetToggleBtn", mainSource);
        foreach (var name in new[] { "HeavyFilterToggle", "GroupToggleBtn", "SystemFilterToggleBtn" })
        {
            Assert.Contains($"AutomationProperties.SetName({name}", mainSource);
        }
    }

    [Fact]
    public Task CompactToolbarControlsHaveRuntimeAccessibleNamesAndTooltips() => OnSta(() =>
    {
        var resources = new ResourceDictionary
        {
            ["SuiteFocusVisual"] = new Style(typeof(Control)),
            ["BoolToVisConverter"] = new BooleanToVisibilityConverter(),
        };
        var view = new CompactProcessView(resources);
        foreach (var name in CompactToolbarControls.Where(name => name is not "WidgetToggleButton"))
        {
            var element = Assert.IsAssignableFrom<FrameworkElement>(view.FindName(name));
            Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(element)), $"{name} has no accessible name");
            Assert.NotNull(element.ToolTip);
        }

        // The visible search overlay already shows the placeholder, so the field must not
        // repeat the same sentence again as a tooltip.
        var search = Assert.IsAssignableFrom<FrameworkElement>(view.FindName("SearchBox"));
        Assert.Null(search.ToolTip);
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(search)));
    });

    [Fact]
    public void EveryConverterReturnsDoNothingFromConvertBack()
    {
        var converters = typeof(ChildIndentMarginConverter).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && type.IsClass &&
                (typeof(IValueConverter).IsAssignableFrom(type) || typeof(IMultiValueConverter).IsAssignableFrom(type)))
            .ToArray();
        Assert.NotEmpty(converters);

        foreach (var type in converters)
        {
            var instance = Assert.IsAssignableFrom<object>(Activator.CreateInstance(type));
            if (instance is IValueConverter single)
            {
                Assert.Same(Binding.DoNothing, single.ConvertBack(null!, typeof(object), null, CultureInfo.InvariantCulture));
            }

            if (instance is IMultiValueConverter multi)
            {
                var result = multi.ConvertBack(null!, [typeof(object), typeof(object)], null, CultureInfo.InvariantCulture);
                Assert.NotNull(result);
                Assert.NotEmpty(result);
                Assert.All(result, value => Assert.Same(Binding.DoNothing, value));
            }
        }
    }

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception exception) { completion.SetException(exception); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
