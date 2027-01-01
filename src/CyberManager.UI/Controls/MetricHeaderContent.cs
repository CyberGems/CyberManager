using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace CyberManager.UI.Controls;

/// <summary>
/// Two-line compact column header: the localized label over the live system total, the way
/// Task Manager shows the machine-wide CPU and memory above each column.
/// </summary>
public sealed class MetricHeaderContent : StackPanel
{
    private readonly TextBlock _label = new();
    private readonly TextBlock _total = new();

    public MetricHeaderContent()
    {
        Orientation = Orientation.Vertical;
        Children.Add(_label);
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

    /// <summary>The column menu lists headers by their text, so this stays the label.</summary>
    public override string ToString() => _label.Text;
}
