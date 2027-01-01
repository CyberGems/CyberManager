using System.Windows;
using System.Windows.Controls;
using CyberManager.UI.Controls;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class ColumnVisibilityMenuTests
{
    [Fact]
    public Task FullGridKeepsTheLastColumnProtectedAndCompactAllowsHidingAll() => OnSta(() =>
    {
        var fullGrid = Grid("Name", "Cpu", "Memory");
        var fullToggles = new List<DataGridColumn>();
        var fullMenu = new MenuItem();
        ColumnVisibilityMenu.Populate(fullMenu.Items, fullGrid,
            column => fullToggles.Add(column), null, allowHideAll: false, keepOpenOnClick: true);
        var fullItems = fullMenu.Items.OfType<MenuItem>().ToArray();
        Assert.Equal(3, fullItems.Length);
        Assert.All(fullItems, item => Assert.True(item.IsEnabled));
        Assert.All(fullItems, item => Assert.True(item.StaysOpenOnClick));
        fullItems[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Single(fullToggles);

        // With two columns hidden, the last visible one cannot be hidden in full mode.
        fullGrid.Columns[1].Visibility = Visibility.Collapsed;
        fullGrid.Columns[2].Visibility = Visibility.Collapsed;
        var protectedMenu = new MenuItem();
        ColumnVisibilityMenu.Populate(protectedMenu.Items, fullGrid,
            column => { }, null, allowHideAll: false, keepOpenOnClick: false);
        var protectedItems = protectedMenu.Items.OfType<MenuItem>().ToArray();
        Assert.False(protectedItems[0].IsEnabled);
        Assert.True(protectedItems[0].IsChecked);
        Assert.True(protectedItems[1].IsEnabled);
        Assert.False(protectedItems[1].IsChecked);
        Assert.True(protectedItems[2].IsEnabled);
        Assert.False(protectedItems[2].IsChecked);

        var compactGrid = Grid("Process", "Pid", "Cpu", "Ram", "Disk");
        var compactMenu = new MenuItem();
        ColumnVisibilityMenu.Populate(compactMenu.Items, compactGrid,
            column => column.Visibility = column.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible,
            null, allowHideAll: true, keepOpenOnClick: true);
        var compactItems = compactMenu.Items.OfType<MenuItem>().ToArray();
        Assert.Equal(5, compactItems.Length);
        Assert.All(compactItems, item => Assert.True(item.IsEnabled));
        foreach (var item in compactItems)
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.All(compactGrid.Columns, column => Assert.Equal(Visibility.Collapsed, column.Visibility));
    });

    private static DataGrid Grid(params string[] headers)
    {
        var grid = new DataGrid { AutoGenerateColumns = false };
        foreach (var header in headers)
            grid.Columns.Add(new DataGridTextColumn { Header = header });
        return grid;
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
