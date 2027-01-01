using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using CyberManager.Core.Engine;

namespace CyberManager.UI.Controls;

/// <summary>
/// Two-line compact column header: the localized label over the live system total, the way
/// Task Manager shows the machine-wide CPU and memory above each column.
/// </summary>
public class MetricHeaderContent : StackPanel
{
    private readonly TextBlock _label = new();
    private readonly TextBlock _total = new();

    protected StackPanel LabelRow { get; } = new() { Orientation = Orientation.Horizontal };

    public MetricHeaderContent()
    {
        Orientation = Orientation.Vertical;
        _label.VerticalAlignment = VerticalAlignment.Center;
        LabelRow.Children.Add(_label);
        Children.Add(LabelRow);
        Children.Add(_total);
        _total.FontSize = 12;
        _total.FontWeight = FontWeights.Bold;
        Typography.SetNumeralAlignment(_total, FontNumeralAlignment.Tabular);
    }

    /// <summary>Column label. Its foreground is inherited, so it follows the header's hover accent.</summary>
    public string Label { get => _label.Text; set => _label.Text = value; }

    /// <summary>System-wide value in the metric's heat colour.</summary>
    public string Total { get => _total.Text; set => _total.Text = value; }
    public Brush TotalBrush { get => _total.Foreground; set => _total.Foreground = value; }

    internal TextBlock TotalElement => _total;
    internal TextBlock LabelElement => _label;

    /// <summary>The column menu lists headers by their text, so this stays the label.</summary>
    public override string ToString() => _label.Text;
}

/// <summary>
/// Compact Disk column header: the live machine-wide disk activity total under the label, with
/// the activity lamp immediately to the right of the caption.
/// </summary>
public sealed class DiskHeaderContent : MetricHeaderContent
{
    public DiskHeaderContent()
    {
        Led = new DiskActivityLed
        {
            LensSize = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(1, 0, 0, 0)
        };
        LabelRow.Children.Add(Led);
    }

    public DiskActivityLed Led { get; }
    public DiskActivityState ActivityState => Led.State;
    public void SetActivity(DiskActivityReading reading) => Led.SetActivity(reading);
}
