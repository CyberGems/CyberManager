using System.Windows;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;

namespace CyberManager.UI;

public partial class App : System.Windows.Application
{
    public static AppSettings Settings { get; private set; } = null!;

    /// <summary>Owns the single-instance mutex for the whole session; also carries the wake-up hook.</summary>
    public static SingleInstance SingleInstance { get; private set; } = null!;

    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);

        // One instance only: a second launch wakes this window instead of opening another copy.
        SingleInstance = new SingleInstance();
        if (!SingleInstance.TryAcquire())
        {
            SingleInstance.SignalExistingInstance();
            Shutdown();
            return;
        }

        // Capture builds only: see the seam's own comment. It sits before the first read
        // so a seeded capture profile loads instead of the user's real one.
#if DEBUG
        AppSettings.ApplyCaptureDirectoryFromEnvironment();
#endif
        Settings = AppSettings.Load();
        Strings.Current = Settings.Language;
        ThemeManager.Apply(Settings.Theme, Settings.AccentTint);
        // Every text field gets the suite-styled context menu (see TextFieldContextMenu).
        TextFieldContextMenu.InstallGlobalHandler();
        // A throwaway profile (capture or desktop E2E) must never repair the real
        // autostart entry: it belongs to the installed copy.
        if (!AppSettings.UsesIsolatedProfile)
        {
            _ = Task.Run(() =>
                StartupManager.EnsureAutoStart(Settings.StartWithWindows, startMinimized: true));
        }
        var w = new MainWindow();
        MainWindow = w;
        w.Show();
    }

    protected override void OnExit(System.Windows.ExitEventArgs e)
    {
        try
        {
            Settings.Save();
        }
        catch (Exception ex)
        {
            // Losing the settings silently made exit-time failures invisible; keep a trail.
            System.Diagnostics.Debug.WriteLine($"Settings save on exit failed: {ex}");
        }
        base.OnExit(e);
    }
}
