using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using CyberManager.Common.I18n;
using CyberManager.UI.Controls;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// Footer zoom control: the full footer shows a magnifier glyph instead of a text label, and the
/// compact footer carries the same 11-17px row text size slider synced with the shared setting.
/// </summary>
[Collection(WpfDesktopSequential.Name)]
public class FooterZoomTests
{
    private const string MagnifierGlyph = "M 18 10 A 7 7 0 1 1 4 10 A 7 7 0 1 1 18 10 M 16 16 L 22 22";
    private static readonly double[] FooterWidths = [500, 560, 700];

    [Fact]
    public void FullFooter_ReplacesScaleLabelWithMagnifierGlyph()
    {
        var main = ReadUiFile("MainWindow.xaml");
        var footer = ExtractBlock(main, "x:Name=\"FullFooter\"", "<!-- Tab 2: Performance View");
        Assert.Contains("x:Name=\"FontSizeSlider\"", footer);
        Assert.Contains("Minimum=\"11\" Maximum=\"17\"", footer);
        Assert.Contains("AutomationProperties.Name=\"{Binding [RowTextSize]", footer);
        Assert.Contains(MagnifierGlyph, footer);
        Assert.DoesNotContain("RowScale", footer);
        Assert.DoesNotContain("RowScale", main);
    }

    [Fact]
    public void CompactFooter_CarriesTheSameZoomSliderAndGlyph()
    {
        var xaml = ReadUiFile(Path.Combine("Controls", "CompactProcessView.xaml"));
        var footer = ExtractBlock(xaml, "x:Name=\"CompactFooter\"", "</UserControl>");
        Assert.Contains("x:Name=\"CompactFontSizeSlider\"", footer);
        Assert.Contains("Minimum=\"11\" Maximum=\"17\"", footer);
        Assert.Contains("AutomationProperties.Name=\"{Binding [RowTextSize]", footer);
        Assert.Contains("ToolTip=\"{Binding [RowTextSize]", footer);
        Assert.Contains("ValueChanged=\"CompactFontSizeSlider_ValueChanged\"", footer);
        Assert.Contains(MagnifierGlyph, footer);
        Assert.DoesNotContain("ContextHintText", footer);
        Assert.DoesNotContain("CompactContextHint", footer);
    }

    [Fact]
    public void ShortcutsSearchBox_UsesATwoArcMagnifierCircle()
    {
        // A single arc whose start and end point are identical is discarded by WPF, which
        // rendered only the handle. The search box must keep the two-arc circle.
        var xaml = ReadUiFile(Path.Combine("Dialogs", "KeyboardShortcutsWindow.xaml"));
        Assert.Contains(MagnifierGlyph, xaml);
        Assert.DoesNotContain("A 7 7 0 1 0 11 11 L 16 16", xaml);
    }

    [Theory]
    [InlineData(11)]
    [InlineData(13)]
    [InlineData(17)]
    public Task CompactSliderDrivesRowFontSizeAndScalesNumericColumns(double size) => OnSta(() =>
    {
        var view = CreateView();
        var raised = new List<double>();
        view.RowFontSizeChanged += (_, value) => raised.Add(value);
        view.RowFontSize = 12;
        var slider = (Slider)view.FindName("CompactFontSizeSlider");
        var label = (TextBlock)view.FindName("CompactFontSizeLabel");
        Assert.Equal(12, slider.Value);

        slider.Value = size;
        Assert.Equal(size, view.RowFontSize);
        Assert.Equal($"{size:F0}px", label.Text);
        Assert.Equal(new[] { size }, raised);

        var grid = (DataGrid)view.FindName("CompactGrid");
        DataGridColumn Column(string sortMemberPath) =>
            grid.Columns.Single(column => column.SortMemberPath == sortMemberPath);

        // Available text width inside a compact numeric cell: column minus 2px cell margin
        // and 16px horizontal padding. At 17px "100.0%" measures ~54px.
        var cpu = Column("CpuPercent");
        var memory = Column("WorkingSetBytes");
        var pid = Column("Pid");
        var disk = Column("DiskBytesPerSecond");
        Assert.True(cpu.Width.Value >= size / 13.0 * 68 - 0.6, $"CPU column too narrow at {size}px");
        Assert.True(memory.Width.Value >= size / 13.0 * 82 - 0.6, $"Memory column too narrow at {size}px");
        Assert.True(pid.Width.Value >= size / 13.0 * 62 - 0.6, $"PID column too narrow at {size}px");
        Assert.True(disk.Width.Value >= size / 13.0 * 80 - 0.6, $"Disk column too narrow at {size}px");
        if (size >= 16)
        {
            Assert.True(cpu.Width.Value - 18 >= 54.3, $"CPU text clips at {size}px");
            Assert.True(disk.Width.Value - 8 >= 83.8, $"Disk text clips at {size}px");
        }

        // Setting the size from outside (the full slider or settings) mirrors into the slider.
        view.RowFontSize = 15;
        Assert.Equal(15, slider.Value);
        Assert.Equal("15px", label.Text);
    });

    [Theory]
    [InlineData("en")]
    [InlineData("es")]
    public Task CompactFooter_NeverOverlapsStatusAndZoomControl(string languageCode) => OnSta(() =>
    {
        var language = Languages.All.Single(l => l.Code == languageCode);
        var previousLanguage = Strings.Current;
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            using var scope = Strings.UseLanguage(language);
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(language.Code);
            var view = CreateView();
            view.ApplyLanguage();
            view.SetStatus("94 processes • Updated 22:23:52");

            foreach (var width in FooterWidths)
            {
                view.Width = width;
                view.Measure(new Size(width, 400));
                view.Arrange(new Rect(0, 0, width, 400));
                view.UpdateLayout();
                Drain();

                var footer = (FrameworkElement)view.FindName("CompactFooter");
                var status = (TextBlock)view.FindName("StatusText");
                var disk = (FrameworkElement)view.FindName("DiskMetricChip");
                var zoom = (FrameworkElement)view.FindName("CompactZoomPanel");
                var slider = (Slider)view.FindName("CompactFontSizeSlider");
                Rect Bounds(FrameworkElement element) =>
                    element.TransformToAncestor(view).TransformBounds(new Rect(element.RenderSize));

                var label = $"{language.Code} width={width}";
                var footerBounds = Bounds(footer);
                var statusBounds = Bounds(status);
                var diskBounds = Bounds(disk);
                var zoomBounds = Bounds(zoom);

                Assert.True(zoomBounds.Width > 0 && zoomBounds.Height > 0, $"{label}: zoom control collapsed");
                Assert.True(slider.ActualWidth >= 80, $"{label}: slider too small");
                // The disk chip sits between the status line and the zoom control and must not
                // squeeze either.
                Assert.True(statusBounds.Right <= diskBounds.Left + 0.5, $"{label}: status overlaps the disk chip");
                Assert.True(diskBounds.Right <= zoomBounds.Left + 0.5, $"{label}: disk chip overlaps zoom");
                Assert.True(diskBounds.Top >= footerBounds.Top - 0.5 && diskBounds.Bottom <= footerBounds.Bottom + 0.5,
                    $"{label}: disk chip leaves the footer");
                Assert.True(zoomBounds.Right <= footerBounds.Right + 0.5, $"{label}: zoom overflows footer");
                Assert.True(zoomBounds.Left >= footerBounds.Left - 0.5, $"{label}: zoom outside footer");
            }

            // A long status at the 500 DIP minimum must truncate instead of squeezing the disk
            // chip or the zoom control out of the footer.
            view.SetStatus("94 processes • Updated 22:23:52 • Filtering heavy processes only");
            view.Width = 500;
            view.Measure(new Size(500, 400));
            view.Arrange(new Rect(0, 0, 500, 400));
            view.UpdateLayout();
            Drain();
            var narrowStatus = (TextBlock)view.FindName("StatusText");
            var narrowDisk = (FrameworkElement)view.FindName("DiskMetricChip");
            var narrowZoom = (FrameworkElement)view.FindName("CompactZoomPanel");
            var narrowFooter = (FrameworkElement)view.FindName("CompactFooter");
            var statusRight = narrowStatus.TransformToAncestor(view).TransformBounds(new Rect(narrowStatus.RenderSize)).Right;
            var narrowDiskBounds = narrowDisk.TransformToAncestor(view).TransformBounds(new Rect(narrowDisk.RenderSize));
            var narrowZoomBounds = narrowZoom.TransformToAncestor(view).TransformBounds(new Rect(narrowZoom.RenderSize));
            var footerRight = narrowFooter.TransformToAncestor(view).TransformBounds(new Rect(narrowFooter.RenderSize)).Right;
            Assert.True(statusRight <= narrowDiskBounds.Left + 0.5, "status overlaps the disk chip with long status");
            Assert.True(narrowDiskBounds.Right <= narrowZoomBounds.Left + 0.5, "disk chip overlaps zoom with long status");
            Assert.True(narrowZoomBounds.Right <= footerRight + 0.5, "zoom overflows footer with long status");
        }
        finally
        {
            Strings.Current = previousLanguage;
            CultureInfo.CurrentCulture = previousCulture;
        }
    });

    private static CompactProcessView CreateView() => new(new ResourceDictionary
    {
        ["SuiteFocusVisual"] = new Style(typeof(Control)),
        ["BoolToVisConverter"] = new BooleanToVisibilityConverter()
    })
    { FontFamily = new FontFamily("Segoe UI") };

    private static void Drain()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static string ExtractBlock(string text, string start, string end)
    {
        var index = text.IndexOf(start, StringComparison.Ordinal);
        Assert.True(index >= 0, $"block starting with {start} not found");
        var close = text.IndexOf(end, index + start.Length, StringComparison.Ordinal);
        Assert.True(close >= 0, $"block starting with {start} has no {end}");
        return text[index..close];
    }

    private static string ReadUiFile(string relativePath)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            var candidate = Path.Combine(directory.FullName, "src", "CyberManager.UI", relativePath);
            if (File.Exists(candidate)) return File.ReadAllText(candidate);
            directory = directory.Parent;
        }

        throw new FileNotFoundException($"Could not locate {relativePath} from the test output folder.");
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
