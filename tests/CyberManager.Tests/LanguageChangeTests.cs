using System.ComponentModel;
using CyberManager.Common.I18n;
using CyberManager.UI.Localization;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// Switching the language at runtime must reach both text mechanisms: the
/// code-behind values and the XAML bindings against <see cref="Loc"/>. Changing
/// the process-wide language is not isolable, so these tests run sequentially.
/// </summary>
[Collection("StringsSequential")]
public class LanguageChangeTests
{
    [Fact]
    public void Current_NotifiesEveryAppliedLanguage()
    {
        var previous = Strings.Current;
        var seen = new List<string>();
        void Handler() => seen.Add(Strings.Current.Code);

        Strings.LanguageChanged += Handler;
        try
        {
            Strings.Current = Lang.Spanish;
            Strings.Current = Lang.English;
        }
        finally
        {
            Strings.LanguageChanged -= Handler;
            Strings.Current = previous;
        }

        Assert.Equal(["es", "en"], seen);
    }

    [Fact]
    public void Loc_InvalidatesIndexerBindingsWhenTheLanguageChanges()
    {
        var previous = Strings.Current;
        var changed = new List<string?>();
        void Handler(object? sender, PropertyChangedEventArgs e) => changed.Add(e.PropertyName);

        Loc.Instance.PropertyChanged += Handler;
        try
        {
            Strings.Current = previous == Languages.Spanish ? Languages.French : Languages.Spanish;
        }
        finally
        {
            Loc.Instance.PropertyChanged -= Handler;
            Strings.Current = previous;
        }

        Assert.Contains("Item[]", changed);
    }
}
