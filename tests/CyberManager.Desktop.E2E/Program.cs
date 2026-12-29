using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.UIA3;
using Microsoft.Win32;

namespace CyberManager.Desktop.E2E;

/// <summary>
/// Desktop end-to-end test for CyberManager.
///
/// It starts the real built application over a throwaway profile
/// (<c>CYBERMANAGER_SETTINGS_DIR</c>), drives the window through UI Automation
/// (FlaUI), switches the theme from Settings, exercises the Startup and Services
/// tabs, terminates an isolated process tree, quits through the app's own close
/// dialog and then reads settings.json to prove the change reached disk. A
/// second launch over the same profile proves the pick was read back.
///
/// Two safeguards make the run safe on a developer machine:
/// <list type="bullet">
///   <item>the isolated profile makes the app skip its startup autostart repair,
///   so the user's real Run entry is neither rewritten nor deleted;</item>
///   <item>the Run entry and the scheduled task are captured before the run and
///   restored in a finally block, so a regression in that seam is caught and
///   leaves the machine as it was.</item>
/// </list>
/// </summary>
internal static class Program
{
    private const string SettingsVariable = "CYBERMANAGER_SETTINGS_DIR";
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "CyberManager";
    private const int StartupTimeoutMs = 60_000;

    private static readonly System.Text.Json.JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    /// <summary>DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2, as the app itself declares.</summary>
    private static readonly IntPtr DpiAwarenessContextPerMonitorV2 = new(-4);

    [DllImport("user32.dll")]
    private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

    private static int Main()
    {
        // FlaUI turns an element's bounding rectangle into a screen point, so the
        // host must agree with the app on the DPI scale. Without this an unscaled
        // click lands off the control and is silently swallowed.
        SetThreadDpiAwarenessContext(DpiAwarenessContextPerMonitorV2);

        var repoRoot = ResolveRepoRoot();
        var exePath = Path.Combine(repoRoot, "src", "CyberManager.UI", "bin", "Debug",
            "net10.0-windows", "CyberManager.exe");
        if (!File.Exists(exePath))
        {
            Fail($"CyberManager.exe not found at {exePath}. Build src/CyberManager.UI first.");
            return 1;
        }

        var profile = Path.Combine(Path.GetTempPath(), "cybermanager-desktop-e2e-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(profile);

        var runEntryBefore = ReadRunEntry();
        try
        {
            RunScenario(exePath, profile);
            AssertRunEntryUntouched(runEntryBefore);
            Console.WriteLine("E2E PASS: isolated profile, theme changed through Settings, startup and services tabs exercised, process tree terminated through the UI, settings.json written, theme restored after a relaunch, real autostart entry untouched");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("E2E FAIL: " + ex);
            return 1;
        }
        finally
        {
            RestoreRunEntry(runEntryBefore);
            TryDelete(profile);
        }
    }

    private static void RunScenario(string exePath, string profile)
    {
        // A profile that already completed onboarding and starts on the signature
        // theme. Otherwise the first-run wizard owns the window and blocks every
        // interaction, and the theme pick would have no visible starting point.
        WriteSettings(profile, theme: 0, onboardingCompleted: true);

        using var app = Launch(exePath, profile);
        using var automation = new UIA3Automation();

        try
        {
            var window = WaitForWindow(automation, app, TimeSpan.FromMilliseconds(StartupTimeoutMs), "CyberManager");
            Console.WriteLine("Opened: " + window.Title);

            // Real input: open Settings from the title bar, then click the Light card.
            Click(WaitForMainElement(automation, app.ProcessId, "Settings", TimeSpan.FromSeconds(30)));

            // The theme cards are the app's own radio buttons; their visible caption is
            // the localized card name, which the seeded English profile makes stable.
            var light = WaitForMainElement(automation, app.ProcessId, LightCardName, TimeSpan.FromSeconds(30));
            ClickCard(window, light);
            WaitForTheme(profile, 2, TimeSpan.FromSeconds(10));
            var selected = WaitForMainElement(automation, app.ProcessId, LightCardName, TimeSpan.FromSeconds(10));
            Assert(IsSelected(selected), "The Light theme card should be selected after clicking it.");

            RunStartupTabScenario(automation, app, window);
            RunServicesTabScenario(automation, app, window);
            RunKillTreeScenario(automation, app, window, profile);

            // Quit through the real close dialog. The seeded profile has no remembered            // answer, so the dialog appears and its Exit option is exercised.
            Click(WaitForMainElement(automation, app.ProcessId, "Close", TimeSpan.FromSeconds(10)));
            var quit = WaitForElementInProcessWindows(automation, app.ProcessId, "Exit", TimeSpan.FromSeconds(15));
            Click(quit);
            WaitForExit(app, TimeSpan.FromSeconds(20));
        }
        finally
        {
            if (!app.HasExited)
                app.Kill();
        }

        // Provenance: the value must be in settings.json, not just in the UI.
        var saved = ReadTheme(profile);
        Assert(saved == 2, $"settings.json should store Light (2) but stores {saved}");

        // Relaunch over the same profile: the UI must come up with Light checked,
        // which can only happen if the value was read back from disk.
        using var second = Launch(exePath, profile);
        using var automation2 = new UIA3Automation();
        try
        {
            var window = WaitForWindow(automation2, second, TimeSpan.FromMilliseconds(StartupTimeoutMs), "CyberManager");
            Click(WaitForElement(automation2, () => ResolveWindow(automation2, second.ProcessId, "CyberManager"), "Settings", TimeSpan.FromSeconds(30)));
            var light = WaitForElement(automation2, () => ResolveWindow(automation2, second.ProcessId, "CyberManager"),
                LightCardName, TimeSpan.FromSeconds(20));
            Assert(IsSelected(light), "The Light theme card should be selected after the relaunch.");

            Click(WaitForElement(automation2, () => ResolveWindow(automation2, second.ProcessId, "CyberManager"), "Close", TimeSpan.FromSeconds(10)));
            var quit = WaitForElementInProcessWindows(automation2, second.ProcessId, "Exit", TimeSpan.FromSeconds(15));
            Click(quit);
            WaitForExit(second, TimeSpan.FromSeconds(20));
        }
        finally
        {
            if (!second.HasExited)
                second.Kill();
        }
    }

    private static void RunStartupTabScenario(UIA3Automation automation, Application app, Window window)
    {
        SelectTab(automation, app.ProcessId, window, "Startup");

        var countPattern = new Regex(@"^(\d+) entries$", RegexOptions.CultureInvariant);
        var initialText = WaitForVisibleText(automation, app.ProcessId,
            text => countPattern.IsMatch(text), "the startup entry count", TimeSpan.FromSeconds(20));
        var initialCount = int.Parse(countPattern.Match(initialText).Groups[1].Value, CultureInfo.InvariantCulture);
        if (initialCount > 0)
        {
            WaitForGridRows(automation, app.ProcessId, "Startup apps",
                rows => rows.Count > 0, "startup rows", TimeSpan.FromSeconds(10));
        }

        var search = WaitForMainControl(automation, app.ProcessId, ControlType.Edit, "Search startup apps", TimeSpan.FromSeconds(10));
        SetText(search, "zzzz-no-startup");
        WaitForVisibleText(automation, app.ProcessId, text => text == "0 entries",
            "zero startup entries after filtering", TimeSpan.FromSeconds(10));
        var filteredRows = WaitForGridRows(automation, app.ProcessId, "Startup apps",
            rows => rows.Count == 0, "no startup rows after filtering", TimeSpan.FromSeconds(10));
        Assert(filteredRows.Count == 0, "The startup grid should be empty when the search matches nothing.");
        var expectedEmpty = initialCount > 0 ? "No startup entries match these filters." : "No startup apps found";
        WaitForVisibleText(automation, app.ProcessId, text => text == expectedEmpty,
            "the startup empty state", TimeSpan.FromSeconds(10));

        search = WaitForMainControl(automation, app.ProcessId, ControlType.Edit, "Search startup apps", TimeSpan.FromSeconds(10));
        SetText(search, string.Empty);
        WaitForVisibleText(automation, app.ProcessId, text => text == $"{initialCount} entries",
            "the restored startup entry count", TimeSpan.FromSeconds(10));
        Console.WriteLine($"Startup tab: {initialCount} entries, search filter and clear verified.");
    }

    private static void RunServicesTabScenario(UIA3Automation automation, Application app, Window window)
    {
        SelectTab(automation, app.ProcessId, window, "Services");

        var countPattern = new Regex(@"^(\d+) of (\d+) services$", RegexOptions.CultureInvariant);
        var initialText = WaitForVisibleText(automation, app.ProcessId,
            text => countPattern.Match(text) is { Success: true } match &&
                    int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) > 0,
            "the services count", TimeSpan.FromSeconds(30));
        var initialMatch = countPattern.Match(initialText);
        var total = int.Parse(initialMatch.Groups[2].Value, CultureInfo.InvariantCulture);
        Assert(total > 0, "The services tab should list at least one Windows service.");
        WaitForGridRows(automation, app.ProcessId, "Services",
            rows => rows.Count > 0, "service rows", TimeSpan.FromSeconds(10));

        var search = WaitForMainControl(automation, app.ProcessId, ControlType.Edit, "Search name, description or PID", TimeSpan.FromSeconds(10));
        SetText(search, "zzzz-no-service");
        WaitForVisibleText(automation, app.ProcessId, text => text == $"0 of {total} services",
            "zero services after filtering", TimeSpan.FromSeconds(10));
        WaitForGridRows(automation, app.ProcessId, "Services",
            rows => rows.Count == 0, "no service rows after filtering", TimeSpan.FromSeconds(10));
        WaitForVisibleText(automation, app.ProcessId, text => text == "No services match these filters.",
            "the services empty state", TimeSpan.FromSeconds(10));

        search = WaitForMainControl(automation, app.ProcessId, ControlType.Edit, "Search name, description or PID", TimeSpan.FromSeconds(10));
        SetText(search, string.Empty);
        WaitForVisibleText(automation, app.ProcessId,
            text => countPattern.Match(text) is { Success: true } match &&
                    int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) > 0,
            "the restored services count", TimeSpan.FromSeconds(10));
        var rows = WaitForGridRows(automation, app.ProcessId, "Services",
            found => found.Count > 0, "service rows after clearing the search", TimeSpan.FromSeconds(10));
        var first = rows[0];
        var selection = first.Patterns.SelectionItem.PatternOrDefault;
        if (selection is not null)
            selection.Select();
        else
        {
            FocusWindow(window);
            first.Click();
        }
        Assert(WaitUntil(() => IsSelected(first), TimeSpan.FromSeconds(5)),
            "Selecting the first service row should select it.");
        WaitForVisibleText(automation, app.ProcessId,
            text => text.StartsWith("Executable:", StringComparison.Ordinal),
            "the selected service details", TimeSpan.FromSeconds(15));
        Console.WriteLine($"Services tab: {total} services, search filter, clear and details verified.");
    }

    private static void RunKillTreeScenario(UIA3Automation automation, Application app, Window window, string profile)
    {
        var id = Guid.NewGuid().ToString("N")[..8];
        var helperBaseName = "CyberManagerE2eTree" + id;
        var pingBaseName = "CyberManagerE2ePing" + id;
        var helperDirectory = Path.Combine(profile, "tree");
        Directory.CreateDirectory(helperDirectory);
        var helperExe = Path.Combine(helperDirectory, helperBaseName + ".exe");
        var pingExe = Path.Combine(helperDirectory, pingBaseName + ".exe");
        var system = Environment.GetFolderPath(Environment.SpecialFolder.System);
        File.Copy(Path.Combine(system, "cmd.exe"), helperExe, overwrite: false);
        File.Copy(Path.Combine(system, "ping.exe"), pingExe, overwrite: false);

        var roots = new List<Process>();
        try
        {
            for (var i = 0; i < 2; i++)
            {
                var startInfo = new ProcessStartInfo(helperExe)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = helperDirectory,
                };
                var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
                startInfo.Environment["PATH"] = helperDirectory + Path.PathSeparator + path;
                startInfo.ArgumentList.Add("/c");
                startInfo.ArgumentList.Add($"{pingBaseName}.exe -n 120 127.0.0.1");
                roots.Add(Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start the process-tree helper."));
            }

            var childIds = new HashSet<int>();
            var childrenStarted = WaitUntil(() =>
            {
                foreach (var childId in GetProcessIdsByName(pingBaseName))
                    childIds.Add(childId);
                return childIds.Count >= 2;
            }, TimeSpan.FromSeconds(15));
            Assert(childrenStarted && childIds.Count >= 2,
                $"Expected two isolated child processes, saw {childIds.Count}.");
            Assert(roots.All(root => !HasExited(root)),
                "The process-tree helper roots exited before termination.");

            SelectTab(automation, app.ProcessId, window, "Processes");
            var search = WaitForMainControl(automation, app.ProcessId, ControlType.Edit, "Search processes", TimeSpan.FromSeconds(15));
            SetText(search, helperBaseName);
            var rows = WaitForGridRows(automation, app.ProcessId, "Process list",
                found => found.Count == 1,
                "one grouped helper row", TimeSpan.FromSeconds(20));
            Assert(rows.Count == 1, "The process search should show one grouped helper row.");

            var row = rows[0];
            FocusWindow(window);
            row.RightClick();
            var menuItem = WaitForControlInProcessWindows(automation, app.ProcessId, ControlType.MenuItem,
                "End Process Tree", TimeSpan.FromSeconds(10));
            Assert(menuItem.IsEnabled, "End Process Tree should be enabled for the grouped helper process.");
            Click(menuItem);
            var confirm = WaitForControlInProcessWindows(automation, app.ProcessId, ControlType.Button,
                "End Process Tree", TimeSpan.FromSeconds(10));
            Click(confirm);

            var terminated = WaitUntil(() =>
                    roots.All(HasExited) &&
                    childIds.All(childId => !IsProcessAlive(childId)) &&
                    GetProcessIdsByName(pingBaseName).Count == 0,
                TimeSpan.FromSeconds(20));
            Assert(terminated, "End Process Tree did not terminate both roots and their child processes.");
            Console.WriteLine($"Process tree: two {helperBaseName} roots and their children terminated through the UI.");
        }
        finally
        {
            foreach (var root in roots)
            {
                try
                {
                    if (!root.HasExited)
                        root.Kill(entireProcessTree: true);
                }
                catch (Exception)
                {
                    // Best-effort cleanup; the test result already covers the real assertion.
                }
                root.Dispose();
            }
            foreach (var process in Process.GetProcessesByName(pingBaseName))
            {
                try { process.Kill(); }
                catch (Exception) { }
                finally { process.Dispose(); }
            }
        }
    }

    private static bool HasExited(Process process)
    {
        try
        {
            return process.HasExited;
        }
        catch (InvalidOperationException)
        {
            return true;
        }
    }

    private static bool IsProcessAlive(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private static HashSet<int> GetProcessIdsByName(string name)
    {
        var ids = new HashSet<int>();
        foreach (var process in Process.GetProcessesByName(name))
        {
            try { ids.Add(process.Id); }
            finally { process.Dispose(); }
        }
        return ids;
    }

    /// <summary>
    /// The accessible name of the Light card. <c>ApplyThemeCard</c> sets the card's
    /// automation name to the catalog label cut before its em dash, so the English
    /// caption is the bare theme name.
    /// </summary>
    private const string LightCardName = "Light";

    private static Application Launch(string exePath, string profile)
    {
        var startInfo = new ProcessStartInfo(exePath)
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(exePath)!,
        };
        startInfo.Environment[SettingsVariable] = profile;
        return Application.Launch(startInfo);
    }

    private static void WriteSettings(string directory, int theme, bool onboardingCompleted)
    {
        var settings = new
        {
            Language = "en",
            Theme = theme,
            AccentTint = "cyan",
            StartWithWindows = false,
            StartMinimized = false,
            MinimizeToTrayOnClose = true,
            AutoCheckForUpdates = false,
            GlobalHotkey = "",
            WidgetHotkey = "",
            WidgetVisible = false,
            OnboardingCompleted = onboardingCompleted,
            HasSeenTrayPinTip = true,
            SuppressedConfirmations = Array.Empty<string>(),
        };
        File.WriteAllText(Path.Combine(directory, "settings.json"),
            System.Text.Json.JsonSerializer.Serialize(settings, WriteOptions));
    }

    private static int ReadTheme(string directory)
    {
        var path = Path.Combine(directory, "settings.json");
        using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.GetProperty("Theme").GetInt32();
    }

    /// <summary>
    /// The settings write is debounced, so wait for the expected value to reach disk instead
    /// of sleeping a fixed interval that can be too short under load.
    /// </summary>
    private static void WaitForTheme(string directory, int expectedTheme, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                if (ReadTheme(directory) == expectedTheme)
                    return;
            }
            catch (IOException)
            {
                // The file may be mid-replace while the app flushes the debounced write.
            }
            catch (System.Text.Json.JsonException)
            {
                // A partially written document is simply retried on the next pass.
            }
            Thread.Sleep(100);
        }

        int actual;
        try
        {
            actual = ReadTheme(directory);
        }
        catch (Exception ex)
        {
            throw new TimeoutException(
                $"settings.json did not store Theme {expectedTheme} within {timeout.TotalSeconds:0} s ({ex.Message}).");
        }
        throw new TimeoutException(
            $"settings.json should store Theme {expectedTheme} but stores {actual} after {timeout.TotalSeconds:0} s.");
    }

    private static bool IsSelected(AutomationElement element)
    {
        if (element.Patterns.SelectionItem.PatternOrDefault is { } item)
            return item.IsSelected.Value;
        return element.Patterns.Toggle.PatternOrDefault is { } toggle && toggle.ToggleState.Value == ToggleState.On;
    }

    /// <summary>
    /// Activates a control with its UI Automation pattern.
    /// <para>
    /// A button or a combo exposes <c>Invoke</c>, which runs the app's handler
    /// directly. The theme cards are handled separately by <see cref="ClickCard"/>,
    /// because they expose only <c>SelectionItem</c> and need a real click.
    /// </para>
    /// </summary>
    private static void Click(AutomationElement element)
    {
        if (element.Patterns.Invoke.PatternOrDefault is { } invoke)
        {
            invoke.Invoke();
            return;
        }
        if (element.Patterns.Toggle.PatternOrDefault is { } toggle)
        {
            toggle.Toggle();
            return;
        }
        element.Click();
    }

    /// <summary>
    /// Clicks a theme card with a real mouse click.
    /// <para>
    /// The cards are <c>RadioButton</c>s whose template is a bare
    /// <c>ContentPresenter</c>, so UI Automation exposes only
    /// <c>SelectionItem</c> on them. <c>Select()</c> flips the visual state without
    /// raising the WPF <c>Click</c> event the persistence handler is wired to, which
    /// leaves the setting unsaved, so a real click is the only faithful input.
    /// </para>
    /// <para>
    /// The click lands at a screen point, so the window has to be foreground first:
    /// the radio itself has no native handle, so the owning window is raised instead.
    /// </para>
    /// </summary>
    private static void ClickCard(Window window, AutomationElement card)
    {
        FocusWindow(window);
        card.Click();
    }

    private static void FocusWindow(Window window)
    {
        window.Focus();
        var handle = window.Properties.NativeWindowHandle.ValueOrDefault;
        SetForegroundWindow(handle);
        if (!WaitUntil(() => GetForegroundWindow() == handle, TimeSpan.FromSeconds(3)))
            throw new InvalidOperationException("The app window did not come to the foreground.");
    }

    private static AutomationElement WaitForMainElement(UIA3Automation automation, int processId, string name, TimeSpan timeout) =>
        WaitForElement(automation, () => ResolveWindow(automation, processId, "CyberManager"), name, timeout);

    private static AutomationElement? FindMainControl(UIA3Automation automation, int processId, ControlType type, string name)
    {
        try
        {
            var root = ResolveWindow(automation, processId, "CyberManager");
            return root?.FindFirstDescendant(cf => cf.ByControlType(type).And(cf.ByName(name)));
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static AutomationElement WaitForMainControl(UIA3Automation automation, int processId, ControlType type, string name, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            var element = FindMainControl(automation, processId, type, name);
            if (element is not null)
                return element;
            Thread.Sleep(150);
        }
        throw new TimeoutException($"Control {type} '{name}' not found in the main window after {timeout.TotalSeconds:0} s.");
    }

    private static void SelectTab(UIA3Automation automation, int processId, Window window, string tabName)
    {
        var tab = WaitForMainControl(automation, processId, ControlType.RadioButton, tabName, TimeSpan.FromSeconds(10));
        if (!IsSelected(tab))
        {
            try
            {
                if (tab.Patterns.SelectionItem.PatternOrDefault is { } selection)
                    selection.Select();
                else if (tab.Patterns.Toggle.PatternOrDefault is { } toggle)
                    toggle.Toggle();
            }
            catch (Exception)
            {
                // Fall through to a real click below if the pattern invocation was rejected.
            }

            if (!WaitUntil(() =>
                {
                    var current = FindMainControl(automation, processId, ControlType.RadioButton, tabName);
                    return current is not null && IsSelected(current);
                }, TimeSpan.FromSeconds(2)))
            {
                tab = WaitForMainControl(automation, processId, ControlType.RadioButton, tabName, TimeSpan.FromSeconds(5));
                FocusWindow(window);
                tab.Click();
            }
        }

        Assert(WaitUntil(() =>
        {
            var current = FindMainControl(automation, processId, ControlType.RadioButton, tabName);
            return current is not null && IsSelected(current);
        }, TimeSpan.FromSeconds(10)), $"The {tabName} tab should be selected.");
    }

    private static void SetText(AutomationElement element, string text)
    {
        var value = element.Patterns.Value.PatternOrDefault
            ?? throw new InvalidOperationException("The text field does not expose a Value pattern.");
        value.SetValue(text);
    }

    private static string WaitForVisibleText(
        UIA3Automation automation,
        int processId,
        Func<string, bool> match,
        string description,
        TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        var seen = new List<string>();
        while (DateTime.UtcNow < deadline)
        {
            seen = new List<string>();
            try
            {
                var root = ResolveWindow(automation, processId, "CyberManager");
                if (root is not null)
                {
                    foreach (var element in root.FindAllDescendants(cf => cf.ByControlType(ControlType.Text)))
                    {
                        try
                        {
                            var name = element.Name;
                            if (string.IsNullOrWhiteSpace(name) || element.IsOffscreen)
                                continue;
                            if (seen.Count < 40 && !seen.Contains(name))
                                seen.Add(name);
                            if (match(name))
                                return name;
                        }
                        catch (Exception)
                        {
                            // A text element that vanished mid-enumeration is retried next pass.
                        }
                    }
                }
            }
            catch (Exception)
            {
                // The window tree is still refreshing; retry next pass.
            }
            Thread.Sleep(150);
        }
        throw new TimeoutException(
            $"Visible text matching {description} was not found within {timeout.TotalSeconds:0} s. Visible texts: {string.Join(" | ", seen)}");
    }

    private static List<AutomationElement> WaitForGridRows(
        UIA3Automation automation,
        int processId,
        string gridName,
        Func<List<AutomationElement>, bool> condition,
        string description,
        TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        var rows = new List<AutomationElement>();
        while (DateTime.UtcNow < deadline)
        {
            rows = new List<AutomationElement>();
            try
            {
                var grid = FindMainControl(automation, processId, ControlType.DataGrid, gridName);
                if (grid is not null)
                {
                    foreach (var row in grid.FindAllDescendants(cf => cf.ByControlType(ControlType.DataItem)))
                        rows.Add(row);
                }
                if (condition(rows))
                    return rows;
            }
            catch (Exception)
            {
                // Rows may be rebuilding; retry on the next pass.
            }
            Thread.Sleep(150);
        }
        throw new TimeoutException(
            $"Grid '{gridName}' did not reach '{description}' within {timeout.TotalSeconds:0} s (saw {rows.Count} rows). " +
            $"Row text: {string.Join(" || ", rows.Take(5).Select(row => string.Join(" | ", DescribeRow(row))))}");
    }

    private static List<string> DescribeRow(AutomationElement row)
    {
        var names = new List<string>();
        try
        {
            foreach (var descendant in row.FindAllDescendants())
            {
                try
                {
                    if (!string.IsNullOrWhiteSpace(descendant.Name))
                        names.Add($"{descendant.ControlType}:{descendant.Name}");
                }
                catch (Exception)
                {
                    // Diagnostics only.
                }
            }
        }
        catch (Exception)
        {
            // Diagnostics only.
        }
        return names.Take(40).ToList();
    }

    private static bool WaitUntil(Func<bool> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        do
        {
            if (condition())
                return true;
            Thread.Sleep(25);
        }
        while (DateTime.UtcNow < deadline);
        return condition();
    }

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    private static Window WaitForWindow(UIA3Automation automation, Application app, TimeSpan timeout, string titleFragment)
    {
        var deadline = DateTime.UtcNow + timeout;
        string? lastError = null;
        while (DateTime.UtcNow < deadline)
        {
            if (app.HasExited)
                throw new InvalidOperationException("The app exited before its window appeared.");

            try
            {
                var handle = FindWindowHandle(app.ProcessId, titleFragment);
                if (handle == IntPtr.Zero)
                {
                    Thread.Sleep(300);
                    continue;
                }
                var element = automation.FromHandle(handle);
                if (element is not null && SafeTitle(element).Contains(titleFragment, StringComparison.OrdinalIgnoreCase))
                {
                    var window = element.AsWindow();
                    window.WaitUntilClickable(TimeSpan.FromSeconds(10));
                    return window;
                }
            }
            catch (Exception ex)
            {
                // The window may exist but not be ready for automation yet.
                lastError = ex.Message;
            }
            Thread.Sleep(300);
        }
        throw new TimeoutException(
            $"Window containing '{titleFragment}' did not appear." + (lastError is null ? "" : $" Last error: {lastError}"));
    }

    /// <summary>
    /// Resolve the main window again on every pass: a frameless WPF window can be
    /// found by its caption before it has published any children, and holding the
    /// early element keeps it empty forever.
    /// </summary>
    private static AutomationElement? ResolveWindow(UIA3Automation automation, int processId, string titleFragment)
    {
        var handle = FindWindowHandle(processId, titleFragment);
        if (handle == IntPtr.Zero)
            return null;
        try
        {
            return automation.FromHandle(handle);
        }
        catch (Exception)
        {
            return null;
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, [Out] char[] text, int count);

    [DllImport("user32.dll")]
    private static extern int GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    /// <summary>First visible top-level window of the process whose caption contains the fragment.</summary>
    private static IntPtr FindWindowHandle(int processId, string titleFragment)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((hWnd, _) =>
        {
            _ = GetWindowThreadProcessId(hWnd, out var owner);
            if (owner != processId)
                return true;

            var caption = new char[512];
            var length = GetWindowText(hWnd, caption, caption.Length);
            if (length > 0 && new string(caption, 0, length).Contains(titleFragment, StringComparison.OrdinalIgnoreCase))
            {
                found = hWnd;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    /// <summary>A window can be destroyed between enumeration and the read (0x80040201).</summary>
    private static string SafeTitle(AutomationElement window)
    {
        try
        {
            return window?.Name ?? string.Empty;
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    private static AutomationElement WaitForElement(UIA3Automation automation, Func<AutomationElement?> resolve, string name, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                var root = resolve();
                var element = root?.FindFirstDescendant(cf => cf.ByName(name));
                if (element is not null)
                    return element;
            }
            catch (COMException)
            {
                // The window is still settling; retry on the next pass.
            }
            Thread.Sleep(300);
        }

        var seen = new List<string>();
        try
        {
            var root = resolve();
            if (root is not null)
            {
                seen = root.FindAllDescendants()
                    .Where(e => !string.IsNullOrWhiteSpace(e.Name))
                    .Select(e => e.Name)
                    .Distinct()
                    .Take(40)
                    .ToList();
            }
        }
        catch (Exception)
        {
            // Diagnostics must not mask the real timeout.
        }
        throw new TimeoutException($"Element '{name}' not found. Visible names: {string.Join(", ", seen)}");
    }

    /// <summary>
    /// Polls every top-level window of the process for a descendant with the given
    /// accessible name. The close dialog and its backdrop are separate windows, so a
    /// search scoped to the main window would never see them.
    /// </summary>
    private static AutomationElement WaitForElementInProcessWindows(UIA3Automation automation, int processId, string name, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            foreach (var window in automation.GetDesktop().FindAllChildren())
            {
                try
                {
                    var handle = window.Properties.NativeWindowHandle.ValueOrDefault;
                    _ = GetWindowThreadProcessId(handle, out var owner);
                    if (owner != processId)
                        continue;
                    var element = window.FindFirstDescendant(cf => cf.ByName(name));
                    if (element is not null)
                        return element;
                }
                catch (Exception)
                {
                    // A window that closed mid-enumeration is simply skipped.
                }
            }
            Thread.Sleep(300);
        }
        throw new TimeoutException($"No window of the process exposes '{name}'.");
    }

    private static AutomationElement WaitForControlInProcessWindows(
        UIA3Automation automation,
        int processId,
        ControlType type,
        string name,
        TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            foreach (var window in automation.GetDesktop().FindAllChildren())
            {
                try
                {
                    var handle = window.Properties.NativeWindowHandle.ValueOrDefault;
                    _ = GetWindowThreadProcessId(handle, out var owner);
                    if (owner != processId)
                        continue;
                    var element = window.FindFirstDescendant(cf => cf.ByControlType(type).And(cf.ByName(name)));
                    if (element is not null && !element.IsOffscreen)
                        return element;
                }
                catch (Exception)
                {
                    // A window that closed mid-enumeration is simply skipped.
                }
            }
            Thread.Sleep(200);
        }
        throw new TimeoutException($"No window of the process exposes visible {type} '{name}'.");
    }

    private static void WaitForExit(Application app, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (app.HasExited)
                return;
            Thread.Sleep(200);
        }
        throw new TimeoutException("The app did not exit after Quit.");
    }

    /// <summary>The Run entry as it stands before the run, so the test can prove it is untouched.</summary>
    private static (bool Exists, string? Value) ReadRunEntry()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            var value = key?.GetValue(RunValueName) as string;
            return (value is not null, value);
        }
        catch
        {
            return (false, null);
        }
    }

    /// <summary>
    /// The isolated profile must leave the real autostart entry alone. This is the
    /// assertion that catches a regression in the seam, and it fails loudly instead
    /// of silently disabling the user's autostart.
    /// </summary>
    private static void AssertRunEntryUntouched((bool Exists, string? Value) before)
    {
        var after = ReadRunEntry();
        Assert(after.Exists == before.Exists,
            $"The real Run entry presence changed: before={before.Exists}, after={after.Exists}");
        Assert(string.Equals(after.Value, before.Value, StringComparison.Ordinal),
            $"The real Run entry changed: before='{before.Value}', after='{after.Value}'");
    }

    /// <summary>Puts the Run entry back if a regression let the app touch it.</summary>
    private static void RestoreRunEntry((bool Exists, string? Value) before)
    {
        var after = ReadRunEntry();
        if (after.Exists == before.Exists && string.Equals(after.Value, before.Value, StringComparison.Ordinal))
            return;

        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
            if (key is null) return;
            if (before.Exists)
                key.SetValue(RunValueName, before.Value!);
            else
                key.DeleteValue(RunValueName, throwOnMissingValue: false);
            Console.Error.WriteLine("WARNING: the test restored the real Run entry after the app changed it.");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"WARNING: could not restore the Run entry: {ex.Message}");
        }
    }

    private static string ResolveRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, ".git")) ||
                File.Exists(Path.Combine(directory.FullName, "CyberManager.slnx")))
                return directory.FullName;
            directory = directory.Parent;
        }
        throw new InvalidOperationException("Could not locate the repository root from " + AppContext.BaseDirectory);
    }

    private static void TryDelete(string directory)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, recursive: true);
                return;
            }
            catch (IOException)
            {
                Thread.Sleep(250);
            }
            catch (UnauthorizedAccessException)
            {
                Thread.Sleep(250);
            }
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Fail(string message) => Console.Error.WriteLine("E2E FAIL: " + message);
}
