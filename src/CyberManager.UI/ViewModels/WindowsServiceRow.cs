using System.ComponentModel;
using CyberManager.Common.I18n;
using CyberManager.Core.Services;

namespace CyberManager.UI.ViewModels;

public sealed class WindowsServiceRow(WindowsServiceEntry entry) : INotifyPropertyChanged
{
    public WindowsServiceEntry Entry { get; private set; } = entry;
    public string Name => Entry.Name;
    public string DisplayName => Entry.DisplayName;
    public string Description => Entry.Description;
    public string ProcessId => Entry.ProcessId > 0 ? Entry.ProcessId.ToString(System.Globalization.CultureInfo.CurrentCulture) : string.Empty;
    public string StateLabel => Strings.T(Entry.State switch
    {
        ServiceState.Stopped => "ServicesState1", ServiceState.StartPending => "ServicesState2",
        ServiceState.StopPending => "ServicesState3", ServiceState.Running => "ServicesState4",
        ServiceState.ContinuePending => "ServicesState5", ServiceState.PausePending => "ServicesState6",
        ServiceState.Paused => "ServicesState7", _ => "ServicesState0"
    });
    public string StartLabel => Strings.T(Entry.StartType switch { 2 when Entry.DelayedStart => "ServicesDelayed", 2 => "ServicesAutomatic", 3 => "ServicesManual", 4 => "ServicesDisabled", _ => "Unknown" });
    public event PropertyChangedEventHandler? PropertyChanged;
    public override string ToString() => DisplayName;
    public bool Update(WindowsServiceEntry value)
    {
        if (Entry == value) return false;
        var previous = Entry;
        Entry = value;
        Raise(nameof(Entry));
        if (previous.DisplayName != value.DisplayName) Raise(nameof(DisplayName));
        if (previous.Description != value.Description) Raise(nameof(Description));
        if (previous.State != value.State) Raise(nameof(StateLabel));
        if (previous.ProcessId != value.ProcessId) Raise(nameof(ProcessId));
        if (previous.StartType != value.StartType || previous.DelayedStart != value.DelayedStart) Raise(nameof(StartLabel));
        return true;
    }
    public void Notify() => Raise(string.Empty);
    private void Raise(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
    public bool Matches(string text, int filter, int? pid)
    {
        text = text.Trim();
        if (pid.HasValue && Entry.ProcessId != pid.Value) return false;
        if (filter == 1 && Entry.State != ServiceState.Running || filter == 2 && Entry.State != ServiceState.Stopped ||
            filter == 3 && Entry.State != ServiceState.Paused || filter == 4 && !Entry.IsPending) return false;
        return string.IsNullOrWhiteSpace(text) || Name.Contains(text, StringComparison.OrdinalIgnoreCase) ||
            DisplayName.Contains(text, StringComparison.OrdinalIgnoreCase) || Description.Contains(text, StringComparison.OrdinalIgnoreCase) ||
            ProcessId.Equals(text.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
