using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using CyberManager.Common.I18n;

namespace CyberManager.UI.Controls;

/// <summary>Resource metric an alert card describes; drives its icon and accent ink.</summary>
internal enum ResourceAlertKind
{
    Cpu,
    Ram,
    Disk,
    Other
}

/// <summary>One structured resource alert shown in the notification surface.</summary>
internal sealed record ResourceAlertMessage(
    ResourceAlertKind Kind,
    string Title,
    string Detail,
    string ActionLabel,
    Action Open)
{
    /// <summary>
    /// Parses the legacy "Title · value\nDetail" captions used by older callers and the
    /// screenshot harness, so both code paths produce the same structured card.
    /// </summary>
    internal static ResourceAlertMessage FromCaption(string? caption, Action open)
    {
        var lines = (caption ?? string.Empty).Split('\n', 2);
        var first = lines[0].Trim();
        var second = lines.Length > 1 ? lines[1].Trim() : string.Empty;
        var separator = first.IndexOf(" · ", StringComparison.Ordinal);
        var title = separator >= 0 ? first[..separator].Trim() : first;
        var value = separator >= 0 ? first[(separator + 3)..].Trim() : string.Empty;

        var kind = title.StartsWith(Strings.T("AlertCpu"), StringComparison.OrdinalIgnoreCase)
            ? ResourceAlertKind.Cpu
            : title.StartsWith(Strings.T("AlertRam"), StringComparison.OrdinalIgnoreCase)
                ? ResourceAlertKind.Ram
                : title.StartsWith(Strings.T("AlertSpace"), StringComparison.OrdinalIgnoreCase)
                    ? ResourceAlertKind.Disk
                    : ResourceAlertKind.Other;

        if (kind == ResourceAlertKind.Disk)
        {
            var detail = string.Join(" · ", new[] { value, second }.Where(part => !string.IsNullOrWhiteSpace(part)));
            return new ResourceAlertMessage(kind, title, detail, Strings.T("AlertOpenLocation"), open);
        }

        var action = string.IsNullOrWhiteSpace(second) ? Strings.T("AlertProcesses") : second;
        return new ResourceAlertMessage(kind, title, value, action, open);
    }
}

/// <summary>
/// One resource-alert row inside the notification card: a metric icon tile, the alert heading,
/// its measured value or volume detail, and a short action line. All colours come from theme
/// resources so Default, Gray and Light stay consistent.
/// </summary>
public partial class ResourceAlertCard : UserControl
{
    private const string CpuGlyph = "M 3 12 H 7 L 9.5 5.5 L 14 18.5 L 16.5 12 H 21";
    private const string RamGlyph = "M 4 7 H 20 V 17 H 4 Z M 7 10 V 14 M 11 10 V 14 M 15 10 V 14 M 7 17 V 20 M 17 17 V 20";
    private const string DiskGlyph = "M 4 6 H 20 V 18 H 4 Z M 7 10 H 17 M 7 14 H 13";
    private const string OtherGlyph = "M 12 3 L 22 20 H 2 Z M 12 9 V 14 M 12 17 V 17.1";

    private ResourceAlertMessage? _message;

    public ResourceAlertCard() => InitializeComponent();

    public event EventHandler? Invoked;

    internal ResourceAlertMessage? Message => _message;
    internal Button ActionButtonControl => ActionButton;
    internal Border IconTileElement => IconTile;
    internal Path IconGlyphElement => IconGlyph;
    internal string Title => TitleText.Text;
    internal string Detail => DetailText.Text;
    internal string ActionLabel => ActionText.Text;

    internal void Bind(ResourceAlertMessage message)
    {
        _message = message;
        TitleText.Text = message.Title;
        DetailText.Text = message.Detail;
        DetailText.Visibility = string.IsNullOrWhiteSpace(message.Detail) ? Visibility.Collapsed : Visibility.Visible;
        ActionText.Text = message.ActionLabel;
        ActionText.Visibility = string.IsNullOrWhiteSpace(message.ActionLabel) ? Visibility.Collapsed : Visibility.Visible;

        var (fillToken, inkToken, glyph) = message.Kind switch
        {
            ResourceAlertKind.Cpu => ("CpuFillBrush", "CpuBrush", CpuGlyph),
            ResourceAlertKind.Ram => ("RamFillBrush", "RamBrush", RamGlyph),
            ResourceAlertKind.Disk => ("DiskFillBrush", "DiskBrush", DiskGlyph),
            _ => ("WarningSoftBrush", "WarningBrush", OtherGlyph)
        };
        IconTile.SetResourceReference(BackgroundProperty, fillToken);
        IconGlyph.Data = Geometry.Parse(glyph);
        IconGlyph.SetResourceReference(Shape.StrokeProperty, inkToken);
        ActionText.SetResourceReference(TextBlock.ForegroundProperty, inkToken);

        var parts = new[] { message.Title, message.Detail, message.ActionLabel }
            .Where(part => !string.IsNullOrWhiteSpace(part));
        AutomationProperties.SetName(ActionButton, string.Join(". ", parts));
    }

    private void ActionButton_Click(object sender, RoutedEventArgs e) => Invoked?.Invoke(this, EventArgs.Empty);
}
