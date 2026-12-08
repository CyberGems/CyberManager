namespace CyberManager.UI;

/// <summary>
/// Marker values the menu templates read from <c>MenuItem.Tag</c>. A row opts into the inline
/// switch by using <see cref="SwitchRow"/>; the template trigger hides the check glyph and shows
/// the shared pill switch. It is declared once so the tray service and the XAML can never drift
/// apart, and the smoke check asserts both sides still use it.
/// </summary>
public static class MenuRowTags
{
    public const string SwitchRow = "SwitchRow";
}
