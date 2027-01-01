using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class HeaderNavigationTests
{
    [Fact]
    public Task ArrowKeysMoveBetweenVisibleHeadersAndSkipHiddenOnes() => OnSta(() =>
    {
        var view = CreateView();
        var window = new Window
        {
            Content = view, Width = 560, Height = 400, Left = -10000, Top = -10000,
            ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual
        };
        try
        {
            window.Show();
            view.ApplyLanguage();
            window.UpdateLayout();
            WpfTestFocus.Activate(window);
            view.ApplyLanguage();
            window.UpdateLayout();
            WpfTestFocus.Drain();

            var grid = (DataGrid)view.FindName("CompactGrid");
            var name = HeaderOf(grid, "Name");
            var pid = HeaderOf(grid, "Pid");
            var cpu = HeaderOf(grid, "CpuPercent");
            var disk = HeaderOf(grid, "DiskBytesPerSecond");
            Assert.True(name.Focus());
            WpfTestFocus.Drain();
            Assert.True(name.IsKeyboardFocused);

            Assert.True(Navigate(grid, name, System.Windows.Input.Key.Right));
            Assert.True(pid.IsKeyboardFocused, "Right should move to the next visible header");

            // Hide PID, then CPU's Left must skip it and reach Process.
            grid.Columns.Single(column => column.SortMemberPath == "Pid").Visibility = Visibility.Collapsed;
            window.UpdateLayout();
            WpfTestFocus.Drain();
            Assert.True(cpu.Focus());
            WpfTestFocus.Drain();
            Assert.True(Navigate(grid, cpu, System.Windows.Input.Key.Left));
            Assert.True(name.IsKeyboardFocused, "Left should skip a hidden header");

            // The rightmost edge consumes Right without moving or dropping header focus.
            Assert.True(disk.Focus());
            WpfTestFocus.Drain();
            Assert.True(Navigate(grid, disk, System.Windows.Input.Key.Right));
            Assert.True(disk.IsKeyboardFocused);
        }
        finally { window.Close(); }
    });

    private static bool Navigate(DataGrid grid, DataGridColumnHeader header, Key key)
    {
        var source = PresentationSource.FromVisual(header) ?? throw new InvalidOperationException("Header has no presentation source");
        var args = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key)
        {
            RoutedEvent = Keyboard.PreviewKeyDownEvent
        };
        return HeaderContextMenu.TryNavigate(grid, header, args);
    }

    private static CompactProcessView CreateView()
    {
        var resources = new ResourceDictionary
        {
            ["SuiteFocusVisual"] = new Style(typeof(Control)),
            ["BoolToVisConverter"] = new BooleanToVisibilityConverter()
        };
        ThemeManager.FillResources(resources, CyberManager.Common.Settings.AppTheme.CyberManager, AccentTints.DefaultId);
        return new CompactProcessView(resources) { FontFamily = new FontFamily("Segoe UI") };
    }

    private static DataGridColumnHeader HeaderOf(DataGrid grid, string sortMemberPath) =>
        Descendants(grid).OfType<DataGridColumnHeader>()
            .Single(item => item.Column?.SortMemberPath == sortMemberPath);

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception error) { completion.SetException(error); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
