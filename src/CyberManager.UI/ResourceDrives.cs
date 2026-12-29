using System.IO;
using System.Runtime.InteropServices;
using CyberManager.Common.Settings;

namespace CyberManager.UI;

internal record ResourceDrive(string Id, string Root, string Label, long Free, long Total)
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetVolumeNameForVolumeMountPoint(string path, [Out] char[] name, int length);

    internal static List<ResourceDrive> Read()
    {
        var result = new List<ResourceDrive>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive.DriveType is not (DriveType.Fixed or DriveType.Removable) || !drive.IsReady)
                    continue;

                var name = new char[128];
                if (GetVolumeNameForVolumeMountPoint(drive.Name, name, name.Length))
                    result.Add(new(new string(name).TrimEnd('\0'), drive.Name, drive.VolumeLabel,
                        drive.AvailableFreeSpace, drive.TotalSize));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                System.Diagnostics.Debug.WriteLine(ex);
            }
        }
        return result;
    }

    internal static Dictionary<string, DriveLimit> Limits(List<ResourceDrive> drives)
    {
        if (App.Settings.DriveAlerts is { } saved) return saved;
        var limits = new Dictionary<string, DriveLimit>();
        var system = drives.Find(d => d.Root == Path.GetPathRoot(Environment.SystemDirectory));
        if (system != null)
        {
            limits[system.Id] = new DriveLimit { Enabled = true };
            App.Settings.DriveAlerts = limits;
        }
        return limits;
    }
}
