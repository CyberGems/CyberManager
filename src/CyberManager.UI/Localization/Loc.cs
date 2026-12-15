using System.ComponentModel;
using System.Windows;
using CyberManager.Common.I18n;

namespace CyberManager.UI.Localization;

/// <summary>
/// Binding source for text that lives in XAML. Every localizable attribute is
/// written as <c>{Binding [Key], Source={x:Static i18n:Loc.Instance}}</c>, so
/// the value comes from the catalog and is re-evaluated when the language
/// changes, without restarting the window.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    /// <summary>Shared instance referenced by XAML through <c>x:Static</c>.</summary>
    public static Loc Instance { get; } = new();

    private Loc()
    {
        // The language is also changed from settings and onboarding, so every
        // path that switches it must invalidate the bindings, not just the code
        // that happens to call ApplyLanguage afterwards.
        Strings.LanguageChanged += OnLanguageChanged;
    }

    private void OnLanguageChanged()
    {
        // A binding can only update its target on the dispatcher that owns it.
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            Refresh();
        }
        else
        {
            dispatcher.BeginInvoke(Refresh);
        }
    }

    /// <summary>Text of one catalog key in the active language.</summary>
    public string this[string key] => Strings.T(key);

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Re-reads every bound string. WPF subscribes to the "Item[]" notification
    /// for indexer bindings, so raising it invalidates all of them at once.
    /// </summary>
    public void Refresh() =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
}
