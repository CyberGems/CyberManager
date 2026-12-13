using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using CyberManager.Common.I18n;

namespace CyberManager.UI.Controls;

internal static class CategoryChipSizing
{
    internal static void ReserveCountWidth(RadioButton button, string catalogKey)
    {
        // Reserve five digits so refreshes and digit-count transitions never move the hardware summary.
        var text = new FormattedText(Strings.T(catalogKey, 88888), CultureInfo.CurrentCulture, button.FlowDirection,
            new Typeface(button.FontFamily, button.FontStyle, button.FontWeight, button.FontStretch), button.FontSize,
            Brushes.Transparent, VisualTreeHelper.GetDpi(button).PixelsPerDip);
        button.MinWidth = Math.Ceiling(text.WidthIncludingTrailingWhitespace) + button.Padding.Left + button.Padding.Right + 2;
        button.SetValue(Typography.NumeralAlignmentProperty, FontNumeralAlignment.Tabular);
    }
}
