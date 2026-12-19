using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.UI.Dialogs;

namespace CyberManager.Keyboard.Smoke;

// Suite Keyboard Everywhere runtime layer for CyberManager (WPF), following
// the CyberSnap in-process harness pattern: real PreviewKeyDown routed
// events raised on shown dialog windows, asserting the actual close
// outcome. This runs in its own process on purpose: creating an
// Application here must never leak into the xUnit test host, whose
// language/theme tests assert process-wide singletons (Strings.Current,
// Application.Current) and broke when an earlier version of these checks
// lived inside CyberManager.Tests.

internal static class Program
{
    private static int _failures;

    private static int Main()
    {
        var thread = new Thread(RunAll);
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Console.WriteLine(_failures == 0
            ? "KEYBOARD PASS CyberManager (About Escape/F1, NewTask Escape, history Down, onboarding Enter/Tab/Escape, shortcuts sheet Escape)"
            : $"KEYBOARD FAIL CyberManager ({_failures} check(s) failed)");
        return _failures == 0 ? 0 : 1;
    }

    private static void RunAll()
    {
        EnsureApp();
        Check("AboutWindow Escape closes", AboutWindow_Escape_ClosesWindow);
        Check("AboutWindow F1 closes", AboutWindow_F1_ClosesWindow);
        Check("NewTaskDialog Escape closes without saving", NewTaskDialog_Escape_ClosesWithoutRunning);
        Check("NewTaskDialog Down selects first history entry", NewTaskDialog_DownInCommandBox_SelectsFirstHistoryEntry);
        Check("OnboardingWindow Enter advances, Tab is trapped and Escape skips", OnboardingWindow_KeyboardFlow);
        Check("KeyboardShortcutsWindow Escape clears search then closes", KeyboardShortcutsWindow_EscapeClearsThenCloses);
        // CloseWindowDialog is not constructed here: its XAML icon is a pack
        // URI resource this host cannot resolve (the recorded choice logic
        // is covered by ConfirmationPreferencesTests). Its Escape/Space
        // handlers are pinned by the static inventory instead.
    }

    private static void Check(string name, Action body)
    {
        try
        {
            body();
            Console.WriteLine($"[PASS] {name}");
        }
        catch (Exception ex)
        {
            _failures++;
            Console.WriteLine($"[FAIL] {name}: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void AboutWindow_Escape_ClosesWindow()
    {
        var window = ShowOffscreen(new AboutWindow());
        try
        {
            Assert(RaisePreviewKey(window, window, Key.Escape).Handled, "Escape should be handled");
            Drain();
            Assert(!window.IsLoaded, "window should be closed after Escape");
        }
        finally { CloseIfOpen(window); }
    }

    private static void AboutWindow_F1_ClosesWindow()
    {
        var window = ShowOffscreen(new AboutWindow());
        try
        {
            Assert(RaisePreviewKey(window, window, Key.F1).Handled, "F1 should be handled");
            Drain();
            Assert(!window.IsLoaded, "window should be closed after F1");
        }
        finally { CloseIfOpen(window); }
    }

    private static void NewTaskDialog_Escape_ClosesWithoutRunning()
    {
        var settings = new AppSettings();
        var saved = false;
        var window = ShowOffscreen(new NewTaskDialog(settings, () => saved = true));
        try
        {
            Assert(RaisePreviewKey(window, window, Key.Escape).Handled, "Escape should be handled");
            Drain();
            Assert(!window.IsLoaded, "window should be closed after Escape");
            Assert(!saved, "nothing should be saved on Escape");
        }
        finally { CloseIfOpen(window); }
    }

    private static void OnboardingWindow_KeyboardFlow()
    {
        var previousLanguage = Strings.Current;
        var settings = new AppSettings
        {
            Language = Lang.English,
            AccentTint = "cyan",
            OnboardingCompleted = false
        };
        Strings.Current = Lang.English;
        OnboardingWindow? window = null;
        try
        {
            window = ShowOffscreen(new OnboardingWindow(settings: settings, persist: false));
            window.Activate();
            Drain();

            var focus = System.Windows.Input.Keyboard.FocusedElement as DependencyObject;
            Assert(focus != null && IsInside(window, focus), "initial focus must be inside the dialog");
            Assert(!ReferenceEquals(focus, window.FindName("CloseBtn")) && !ReferenceEquals(focus, window.FindName("SkipBtn")),
                "initial focus must not be on close or skip");

            var heading = (TextBlock)window.FindName("WelcomeHeadingText");
            System.Windows.Input.Keyboard.Focus(heading);
            Drain();
            var enter = RaisePreviewKey(window, heading, Key.Enter);
            Assert(enter.Handled, "Enter on the step content should be handled");
            Drain();
            Assert(window.CurrentStep == 1, $"Enter should advance to step 2, got step {window.CurrentStep + 1}");

            var next = (Button)window.FindName("NextBtn");
            System.Windows.Input.Keyboard.Focus(next);
            Drain();
            var tab = RaisePreviewKey(window, next, Key.Tab);
            Assert(tab.Handled, "Tab should be trapped by the dialog");
            Drain();
            var after = System.Windows.Input.Keyboard.FocusedElement as DependencyObject;
            Assert(after != null && IsInside(window, after) && !ReferenceEquals(after, next),
                "Tab must move focus and keep it inside the dialog");

            var escape = RaisePreviewKey(window, window, Key.Escape);
            Assert(escape.Handled, "Escape should be handled");
            Drain();
            Assert(!window.IsLoaded, "Escape should close the onboarding dialog");
            Assert(settings.OnboardingCompleted, "Escape should complete onboarding");
            Assert(window.CompletedNormally, "Escape should complete normally");
        }
        finally
        {
            if (window != null && window.IsLoaded) window.Close();
            Strings.Current = previousLanguage;
        }
    }

    private static bool IsInside(Window window, DependencyObject element)
    {
        DependencyObject? current = element;
        while (current != null)
        {
            if (ReferenceEquals(current, window)) return true;
            current = current is System.Windows.Media.Visual
                ? System.Windows.Media.VisualTreeHelper.GetParent(current) ?? LogicalTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }
        return false;
    }

    private static void KeyboardShortcutsWindow_EscapeClearsThenCloses()
    {
        var settings = new AppSettings();
        var window = ShowOffscreen(new KeyboardShortcutsWindow(settings));
        try
        {
            var search = (TextBox)window.FindName("SearchBox");
            SearchText(search, "Ctrl+1");
            Drain();
            Assert(search.Text == "Ctrl+1", $"expected query to stay in the field, got '{search.Text}'");

            Assert(RaisePreviewKey(window, search, Key.Escape).Handled, "first Escape should be handled");
            Drain();
            Assert(window.IsLoaded, "first Escape should keep the sheet open after clearing the query");
            Assert(search.Text == string.Empty, "first Escape should clear the query");

            Assert(RaisePreviewKey(window, search, Key.Escape).Handled, "second Escape should be handled");
            Drain();
            Assert(!window.IsLoaded, "second Escape should close the sheet");
        }
        finally { CloseIfOpen(window); }
    }

    private static void SearchText(TextBox search, string text)
    {
        search.Text = text;
        search.SelectAll();
    }

    private static void NewTaskDialog_DownInCommandBox_SelectsFirstHistoryEntry()    {
        var settings = new AppSettings();
        settings.RecordTask("notepad.exe");
        settings.RecordTask("calc.exe");
        var window = ShowOffscreen(new NewTaskDialog(settings, () => { }));
        try
        {
            var commandBox = (TextBox)window.FindName("CommandBox");
            var historyList = (ListBox)window.FindName("HistoryList");
            commandBox.Focus();
            Drain();

            var args = RaisePreviewKey(window, commandBox, Key.Down);

            Assert(args.Handled, "Down in the command box should be handled");
            Assert(historyList.SelectedIndex == 0, $"expected first history entry selected, got {historyList.SelectedIndex}");
            Assert(historyList.SelectedItem as string == "calc.exe", $"expected calc.exe, got {historyList.SelectedItem}");
            Assert(commandBox.Text == "calc.exe", $"selection should copy into the command box, got '{commandBox.Text}'");
        }
        finally { CloseIfOpen(window); }
    }

    // The dialog XAMLs reference application-level styles (App.xaml), so an
    // Application carrying the shipped resources must exist on this STA
    // thread before any dialog is constructed. WPF registers the
    // Application per dispatcher, and StaticResource lookup follows the
    // current dispatcher's Application, so every test thread needs its
    // own instance. OnStartup does not run (no engine, tray or lock);
    // App.Settings is seeded because dialog code reads it directly.
    private static void EnsureApp()
    {
        // The host may already have created an empty Application on this
        // dispatcher, so new App() is not reliable here. Instead the
        // shipped Application.Resources are merged element by element
        // (parsing the whole file loose chokes on template TargetName
        // setters; skipping those styles is fine for dialog construction).
        Application? app;
        try
        {
            app = new Application();
            // Closing a dialog must not shut the shared Application down.
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        }
        catch (InvalidOperationException)
        {
            app = Application.Current;
        }
        var path = FindRepositoryFile(Path.Combine("src", "CyberManager.UI", "App.xaml"));
        var document = System.Xml.Linq.XDocument.Load(path);
        var presentation = System.Xml.Linq.XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml/presentation");
        var resourcesElement = document.Root!.Element(presentation + "Application.Resources");
        Assert(resourcesElement != null, "App.xaml Application.Resources not found");
        var xmlnsAttrs = document.Root!.Attributes()
            .Where(a => a.IsNamespaceDeclaration)
            .Select(a => new System.Xml.Linq.XAttribute(a));
        foreach (var child in resourcesElement!.Elements())
        {
            try
            {
                var wrapper = new System.Xml.Linq.XElement(
                    presentation + "ResourceDictionary", xmlnsAttrs, new System.Xml.Linq.XElement(child));
                var parsed = (ResourceDictionary)System.Windows.Markup.XamlReader.Parse(wrapper.ToString());
                app!.Resources.MergedDictionaries.Add(parsed);
            }
            catch
            {
                // Styles the loose parser cannot build (template TargetName
                // setters) are skipped; dialogs only need the key hints and
                // focus visuals that do parse.
            }
        }
        if (CyberManager.UI.App.Settings == null)
        {
            var prop = typeof(CyberManager.UI.App).GetProperty(
                nameof(CyberManager.UI.App.Settings),
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            prop!.SetValue(null, new AppSettings());
        }
    }

    private static string FindRepositoryFile(string relativePath)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            var candidate = Path.Combine(directory.FullName, relativePath);
            if (File.Exists(candidate)) return candidate;
            directory = directory.Parent;
        }
        throw new FileNotFoundException($"Could not find repository file '{relativePath}'.");
    }

    private static T ShowOffscreen<T>(T window) where T : Window
    {
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -10000;
        window.Top = -10000;
        window.Show();
        Drain();
        return window;
    }

    private static KeyEventArgs RaisePreviewKey(Window window, UIElement source, Key key)
    {
        var args = new KeyEventArgs(
            System.Windows.Input.Keyboard.PrimaryDevice,
            PresentationSource.FromVisual(window),
            0,
            key)
        {
            RoutedEvent = UIElement.PreviewKeyDownEvent,
            Source = source,
        };
        source.RaiseEvent(args);
        return args;
    }

    private static void CloseIfOpen(Window window)
    {
        if (window.IsLoaded) window.Close();
        Drain();
    }

    private static void Drain()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(
            DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
}
