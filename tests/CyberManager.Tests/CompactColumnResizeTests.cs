using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using CyberManager.Common.Models;
using CyberManager.Common.Settings;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// Compact grid resizing must behave like full mode: every header gripper keeps full mode's
/// hit width, the Process fill column stops competing with the fixed columns when a drag starts,
/// and columns that no longer fit scroll horizontally instead of squeezing their neighbours.
/// </summary>
[Collection(WpfDesktopSequential.Name)]
public class CompactColumnResizeTests
{
    private static readonly string[] FixedColumns = ["Pid", "CpuPercent", "WorkingSetBytes", "DiskBytesPerSecond"];
    private static readonly string[] OtherColumns = ["Name", "Pid", "WorkingSetBytes", "DiskBytesPerSecond"];
    [Fact]
    public Task GrippersAndHorizontalScrollMatchFullMode() => OnSta(() =>
    {
        using var fixture = new Fixture();
        var grid = fixture.Grid;
        var scroll = FindScrollViewer(grid);
        Assert.Equal(ScrollBarVisibility.Auto, ScrollViewer.GetHorizontalScrollBarVisibility(grid));
        Assert.NotNull(scroll);

        var cpu = Column(grid, "CpuPercent");
        var disk = Column(grid, "DiskBytesPerSecond");
        Assert.True(cpu.Width.Value >= cpu.MinWidth, "CPU declared width is below its minimum");
        Assert.True(disk.Width.Value >= disk.MinWidth, "Disk declared width is below its minimum");

        foreach (var header in Headers(grid))
        {
            header.ApplyTemplate();
            var left = Assert.IsType<Thumb>(header.Template.FindName("PART_LeftHeaderGripper", header));
            var right = Assert.IsType<Thumb>(header.Template.FindName("PART_RightHeaderGripper", header));
            Assert.Equal(8, left.Width);
            Assert.Equal(8, right.Width);
            Assert.Equal(Cursors.SizeWE, left.Cursor);
            Assert.Equal(Cursors.SizeWE, right.Cursor);
        }
    });

    [Fact]
    public Task ResizingProcessColumnKeepsFixedColumnsAndScrollsInsteadOfSqueezing() => OnSta(() =>
    {
        using var fixture = new Fixture();
        var grid = fixture.Grid;
        var name = Column(grid, "Name");
        Assert.True(name.Width.IsStar);
        var before = Widths(grid);

        var gripper = RightGripper(grid, "Name");
        gripper.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
        Assert.True(name.Width.IsAbsolute, "starting the drag did not freeze the star column");
        Assert.Equal(before["Name"], name.Width.Value, 1);
        Drag(gripper, 40, grid, started: true);

        var after = Widths(grid);
        Assert.Equal(before["Name"] + 40, after["Name"], 1.5);
        foreach (var key in FixedColumns)
            Assert.Equal(before[key], after[key], 0.5);

        var scroll = FindScrollViewer(grid)!;
        Assert.Equal(Visibility.Visible, scroll.ComputedHorizontalScrollBarVisibility);
        Assert.True(scroll.ExtentWidth > scroll.ViewportWidth + 1, "resized list did not become horizontally scrollable");
    });

    [Fact]
    public Task ResizingFixedColumnLeavesProcessFillAndNeighboursAlone() => OnSta(() =>
    {
        using var fixture = new Fixture();
        var grid = fixture.Grid;
        var before = Widths(grid);

        var gripper = RightGripper(grid, "CpuPercent");
        Drag(gripper, 25, grid);

        var after = Widths(grid);
        Assert.Equal(before["CpuPercent"] + 25, after["CpuPercent"], 1.5);
        foreach (var key in OtherColumns)
            Assert.Equal(before[key], after[key], 0.5);

        var scroll = FindScrollViewer(grid)!;
        Assert.Equal(Visibility.Visible, scroll.ComputedHorizontalScrollBarVisibility);
        Assert.True(scroll.ExtentWidth > scroll.ViewportWidth + 1, "widened column did not overflow into horizontal scroll");
    });

    private static Dictionary<string, double> Widths(DataGrid grid) =>
        grid.Columns.ToDictionary(column => column.SortMemberPath, column => column.ActualWidth);

    private static DataGridColumn Column(DataGrid grid, string sortMemberPath) =>
        grid.Columns.Single(column => column.SortMemberPath == sortMemberPath);

    private static Thumb RightGripper(DataGrid grid, string sortMemberPath)
    {
        var header = Headers(grid).Single(item => item.Column?.SortMemberPath == sortMemberPath);
        header.ApplyTemplate();
        return Assert.IsType<Thumb>(header.Template.FindName("PART_RightHeaderGripper", header));
    }

    private static void Drag(Thumb gripper, double delta, DataGrid grid, bool started = false)
    {
        if (!started)
            gripper.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
        gripper.RaiseEvent(new DragDeltaEventArgs(delta, 0) { RoutedEvent = Thumb.DragDeltaEvent });
        grid.UpdateLayout();
        Drain();
        gripper.RaiseEvent(new DragCompletedEventArgs(delta, 0, false) { RoutedEvent = Thumb.DragCompletedEvent });
    }

    private static IEnumerable<DataGridColumnHeader> Headers(DataGrid grid) =>
        Descendants(grid).OfType<DataGridColumnHeader>().Where(header => header.Column is not null);

    private static ScrollViewer? FindScrollViewer(DependencyObject root) =>
        Descendants(root).OfType<ScrollViewer>().FirstOrDefault();

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    private static void Drain()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private sealed class Fixture : IDisposable
    {
        internal CompactProcessView View { get; }
        internal Window Window { get; }
        internal DataGrid Grid { get; }

        internal Fixture()
        {
            var resources = new ResourceDictionary
            {
                ["SuiteFocusVisual"] = new Style(typeof(Control)),
                ["BoolToVisConverter"] = new BooleanToVisibilityConverter()
            };
            ThemeManager.FillResources(resources, AppTheme.CyberManager, AccentTints.DefaultId);
            View = new CompactProcessView(resources) { FontFamily = new FontFamily("Segoe UI") };
            View.ItemsSource = Enumerable.Range(1, 12).Select(pid => new ProcessInfo { Pid = pid, Name = $"proc-{pid}" }).ToList();
            Window = new Window
            {
                Content = View,
                Width = 560,
                Height = 400,
                Left = -10000,
                Top = -10000,
                ShowActivated = false,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual
            };
            Window.Show();
            Window.UpdateLayout();
            Drain();
            Grid = (DataGrid)View.FindName("CompactGrid");
        }

        public void Dispose() => Window.Close();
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
