using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace CyberManager.UI.Controls;

/// <summary>
/// Visual-only switch used as a state indicator inside a row that already exposes the same
/// state to assistive technology (the tray widget menu item carries a TogglePattern and its
/// label). It keeps the shared <c>SuiteToggleSwitch</c> look but contributes no automation
/// peer, so a screen reader announces one toggle row instead of a row plus an unnamed
/// check box. Rendering and theme tokens stay in the shared style.
/// </summary>
public sealed class DecorativeToggleSwitch : CheckBox
{
    protected override AutomationPeer? OnCreateAutomationPeer() => null;
}
