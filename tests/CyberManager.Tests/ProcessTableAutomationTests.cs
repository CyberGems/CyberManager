using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Threading;
using CyberManager.Common.Models;
using CyberManager.UI.ViewModels;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class ProcessTableAutomationTests
{
    [DllImport("user32.dll", EntryPoint = "SendMessageW", ExactSpelling = true)]
    private static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [Fact]
    public Task ReorderingRetainsAccessibleRowsSelectionAndUpdatedCellValues() => OnSta(() =>
    {
        var model = new ProcessListViewModel();
        var started = DateTime.UtcNow;
        var rows = Enumerable.Range(1, 100).Select(pid => new ProcessInfo { Pid = pid, StartTime = started, Name = $"CyberGems-{pid}" }).ToArray();
        model.Update(rows);
        var grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, SelectionUnit = DataGridSelectionUnit.FullRow,
            EnableRowVirtualization = true, ItemsSource = model.Items };
        grid.Columns.Add(new DataGridTextColumn { Binding = new Binding(nameof(ProcessInfo.Name)), Header = "Process" });
        grid.Columns.Add(new DataGridTextColumn { Binding = new Binding(nameof(ProcessInfo.CpuFormatted)), Header = "CPU" });
        var window = new Window { Content = grid, Width = 600, Height = 400, Left = -10000, Top = -10000,
            ShowInTaskbar = false, ShowActivated = false };
        try
        {
            window.Show(); window.UpdateLayout(); Drain();
            // Initialize the native automation root just as a UIA client does. Creating
            // managed peers alone does not attach them to a window on a client-free CI desktop.
            SendMessage(new WindowInteropHelper(window).Handle, 0x003D /* WM_GETOBJECT */,
                IntPtr.Zero, new IntPtr(-25) /* UiaRootObjectId */);
            // Connect the grid's managed peers to that root before requesting providers.
            var root = Assert.IsType<WindowAutomationPeer>(UIElementAutomationPeer.CreatePeerForElement(window));
            Assert.NotEmpty(root.GetChildren());
            var peer = Assert.IsType<DataGridAutomationPeer>(UIElementAutomationPeer.CreatePeerForElement(grid));
            Assert.NotNull(peer.GetPattern(PatternInterface.Table));
            Assert.NotNull(peer.GetPattern(PatternInterface.Scroll));
            Assert.NotNull(peer.GetPattern(PatternInterface.ItemContainer));
            var provider = Assert.IsAssignableFrom<IGridProvider>(peer.GetPattern(PatternInterface.Grid));
            Assert.Equal(100, provider.RowCount);
            Assert.Equal(2, provider.ColumnCount);
            var rowPeer = peer.GetChildren().OfType<DataGridItemAutomationPeer>().First(item => ReferenceEquals(item.Item, rows[1]));
            Assert.IsAssignableFrom<ISelectionItemProvider>(rowPeer.GetPattern(PatternInterface.SelectionItem)).Select();
            Assert.Same(rows[1], grid.SelectedItem);
            model.Update(Enumerable.Range(2, 99).Append(1).Select(pid => new ProcessInfo
                { Pid = pid, StartTime = started, Name = $"CyberGems-{pid}", CpuPercent = 42.5 }).ToArray());
            window.UpdateLayout(); Drain();
            Assert.Same(rows[1], grid.SelectedItem);
            Assert.Same(rowPeer, peer.GetChildren().OfType<DataGridItemAutomationPeer>().First(item => ReferenceEquals(item.Item, rows[1])));
            var cell = new DataGridCellItemAutomationPeer(rows[1], grid.Columns[1]);
            var value = Assert.IsAssignableFrom<IValueProvider>(cell.GetPattern(PatternInterface.Value));
            Assert.Equal(rows[1].CpuFormatted, value.Value);
            // A client can still request an off-screen row via Grid, which realizes it.
            Assert.NotNull(provider.GetItem(99, 0));
            Assert.Equal(100, provider.RowCount);
            Assert.Same(rows[1], grid.SelectedItem);
        }
        finally { window.Close(); }
    });

    private static void Drain()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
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
