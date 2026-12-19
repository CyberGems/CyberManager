namespace CyberManager.UI.Controls;

/// <summary>
/// Caption for the compact metric pills. At narrow title-bar widths the pills show the initial
/// of the localized function name (C / R / D) instead of the full CPU / RAM / DISK caption.
/// </summary>
internal static class MetricPillLabel
{
    public static string Caption(string label, bool abbreviated)
    {
        if (!abbreviated) return label;
        var trimmed = label.Trim();
        return trimmed.Length == 0 ? label : trimmed[..1].ToUpperInvariant();
    }
}
