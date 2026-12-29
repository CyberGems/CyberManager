using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;

namespace CyberManager.UI.Views;

public partial class SettingsView
{
    private int _alertRevision;

    private void BuildAlertRows()
    {
        AlertRows.Children.Clear();
        var settings = App.Settings;
        AddAlertRow(Strings.T("AlertCpu"), settings.CpuAlert, settings.CpuLimit,
            enabled => settings.CpuAlert = enabled, value => settings.CpuLimit = value);
        AddAlertRow(Strings.T("AlertRam"), settings.RamAlert, settings.RamLimit,
            enabled => settings.RamAlert = enabled, value => settings.RamLimit = value);

        var heading = new TextBlock { Text = Strings.T("AlertSpace"), Margin = new Thickness(0, 14, 0, 2),
            FontWeight = FontWeights.SemiBold };
        heading.SetResourceReference(ForegroundProperty, "TextBrush");
        AlertRows.Children.Add(heading);
        var revision = ++_alertRevision;
        if (IsLoaded) _ = LoadDriveRowsAsync(revision);
    }

    private async Task LoadDriveRowsAsync(int revision)
    {
        var drives = await Task.Run(ResourceDrive.Read).ConfigureAwait(false);
        await Dispatcher.InvokeAsync(() =>
        {
            if (revision == _alertRevision && IsLoaded) AddDriveRows(drives);
        });
    }

    private void AddDriveRows(List<ResourceDrive> drives)
    {
        var settings = App.Settings;
        var limits = ResourceDrive.Limits(drives);
        foreach (var id in drives.Select(d => d.Id).Union(limits.Keys))
        {
            var drive = drives.Find(d => d.Id == id);
            var limit = limits.GetValueOrDefault(id) ?? new DriveLimit();
            var caption = drive == null ? $"{id} · {Strings.T("AlertOffline")}" :
                $"{drive.Root} {drive.Label} · {Strings.T("AlertFree", drive.Free / 1073741824d)}";
            AddAlertRow(caption, limit.Enabled, limit.Minimum, enabled =>
            {
                limit.Enabled = enabled;
                limits[id] = limit;
                settings.DriveAlerts = limits;
            }, value => limit.Minimum = value, limit);
        }
    }

    private void AddAlertRow(string caption, bool enabled, int value, Action<bool> toggle,
        Action<int> change, DriveLimit? drive = null)
    {
        var row = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        AlertRows.Children.Add(row);
        var check = new CheckBox { IsChecked = enabled, VerticalAlignment = VerticalAlignment.Center };
        check.SetResourceReference(StyleProperty, "SuiteToggleSwitch");
        AutomationProperties.SetName(check, caption);
        row.Children.Add(check);
        var options = new StackPanel { Orientation = Orientation.Horizontal, IsEnabled = enabled };
        DockPanel.SetDock(options, Dock.Right);
        row.Children.Add(options);
        var label = new TextBlock { Text = caption, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 8, 0), TextWrapping = TextWrapping.Wrap };
        label.SetResourceReference(ForegroundProperty, "TextBrush");
        row.Children.Add(label);
        check.Click += (_, _) =>
        {
            options.IsEnabled = check.IsChecked == true;
            toggle(options.IsEnabled);
            SaveAndNotify();
        };

        ComboBox Picker(int width)
        {
            var picker = new ComboBox { Width = width, Height = 32, Margin = new Thickness(6, 0, 0, 0) };
            picker.SetResourceReference(StyleProperty, "ModernComboBox");
            AutomationProperties.SetName(picker, caption);
            options.Children.Add(picker);
            return picker;
        }

        var threshold = Picker(100);
        var unit = Picker(84);
        unit.Items.Add("%");
        if (drive != null) unit.Items.Add(Strings.T("AlertGB"));
        unit.SelectedIndex = drive?.InGigabytes == true ? 1 : 0;
        if (drive == null)
        {
            options.Children.Remove(unit);
            var percent = new TextBlock { Text = "%", Width = 84, TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            percent.SetResourceReference(ForegroundProperty, "TextBrush");
            options.Children.Add(percent);
        }

        void Populate()
        {
            threshold.ItemsSource = unit.SelectedIndex == 1
                ? Enumerable.Range(1, 100).Concat(Enumerable.Range(11, 90).Select(n => n * 10)).ToArray()
                : Enumerable.Range(1, 99).ToArray();
            threshold.SelectedItem = value;
        }
        Populate();
        threshold.SelectionChanged += (_, _) =>
        {
            if (threshold.SelectedItem is not int selected) return;
            value = selected;
            change(value);
            SaveAndNotify();
        };
        unit.SelectionChanged += (_, _) =>
        {
            if (drive == null) return;
            drive.InGigabytes = unit.SelectedIndex == 1;
            if (!drive.InGigabytes) value = Math.Min(value, 99);
            change(value);
            Populate();
            SaveAndNotify();
        };
    }
}
