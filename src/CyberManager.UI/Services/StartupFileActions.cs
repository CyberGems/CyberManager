using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using CyberManager.Common.Models;
using CyberManager.Core.Engine;

namespace CyberManager.UI.Services;

internal interface IStartupFileActions
{
    string? ResolveTarget(StartupAppInfo entry);
    void OpenLocation(string path);
    void ShowProperties(string path, IntPtr owner);
    void SearchOnline(string name);
}

internal sealed class StartupFileActions : IStartupFileActions
{
    public string? ResolveTarget(StartupAppInfo entry)
    {
        var path = StartupAppsCollector.ExtractExecutablePath(entry.Command);
        // Do not guess the current directory for unresolved commands or shell verbs.
        return path != null && Path.IsPathFullyQualified(path) && File.Exists(path) ? Path.GetFullPath(path) : null;
    }

    public void SearchOnline(string name) =>
        Process.Start(new ProcessStartInfo(BuildSearchUrl(name)) { UseShellExecute = true })?.Dispose();

    internal static string BuildSearchUrl(string name) => "https://www.google.com/search?q=" + Uri.EscapeDataString(name);

    public void OpenLocation(string path)
    {
        var result = SHParseDisplayName(path, IntPtr.Zero, out var item, 0, out _);
        try
        {
            Marshal.ThrowExceptionForHR(result);
            // With no child array, the absolute PIDL selects the file in its parent.
            Marshal.ThrowExceptionForHR(SHOpenFolderAndSelectItems(item, 0, IntPtr.Zero, 0));
        }
        finally { if (item != IntPtr.Zero) Marshal.FreeCoTaskMem(item); }
    }

    public void ShowProperties(string path, IntPtr owner)
    {
        var info = new ShellExecuteInfo
        {
            Size = Marshal.SizeOf<ShellExecuteInfo>(), Mask = 0x0000040C,
            Owner = owner, Verb = "properties", File = path, Show = 1
        };
        if (!ShellExecuteEx(ref info)) throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellExecuteInfo
    {
        public int Size;
        public uint Mask;
        public IntPtr Owner;
        [MarshalAs(UnmanagedType.LPWStr)] public string? Verb;
        [MarshalAs(UnmanagedType.LPWStr)] public string? File;
        [MarshalAs(UnmanagedType.LPWStr)] public string? Parameters;
        [MarshalAs(UnmanagedType.LPWStr)] public string? Directory;
        public int Show;
        public IntPtr Instance, ItemIdList;
        [MarshalAs(UnmanagedType.LPWStr)] public string? Class;
        public IntPtr ClassKey;
        public uint HotKey;
        public IntPtr Icon, Process;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHParseDisplayName(string name, IntPtr bindContext, out IntPtr item, uint attributes, out uint foundAttributes);
    [DllImport("shell32.dll")]
    private static extern int SHOpenFolderAndSelectItems(IntPtr folder, uint count, IntPtr children, uint flags);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShellExecuteEx(ref ShellExecuteInfo info);
}
