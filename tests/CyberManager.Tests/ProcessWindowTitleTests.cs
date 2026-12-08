using System.Runtime.InteropServices;
using CyberManager.Core.Engine;
using Xunit;

namespace CyberManager.Tests;

[CollectionDefinition("Process window titles", DisableParallelization = true)]
public sealed class ProcessWindowTitleTestGroup;

[Collection("Process window titles")]
public sealed class ProcessWindowTitleTests
{
    private const uint WsVisible = 0x10000000;
    private const uint WsPopup = 0x80000000;
    private const uint WsExToolWindow = 0x00000080;
    private const uint TauriExtendedStyle = WsExToolWindow | 0x08000000 | 0x00080000 | 0x00000020;

    [Theory]
    [InlineData("CyberPaste", "me.cybergems.cyberpaste-siw", true, false)]
    [InlineData("CyberWords", "me.cybergems.cyberwords-siw", false, false)]
    [InlineData("CyberPaste", "me.cybergems.cyberpaste-siw", true, true)]
    [InlineData("CyberWords", "me.cybergems.cyberwords-siw", false, true)]
    public void WindowTitles_IgnoreTauriEventTargetRegardlessOfEnumerationOrder(
        string title, string auxiliaryTitle, bool auxiliaryOnTop, bool mainIsToolWindow)
    {
        var main = CreateWindow(title, mainIsToolWindow ? WsExToolWindow : 0);
        var auxiliary = CreateWindow(auxiliaryTitle, TauriExtendedStyle);
        try
        {
            Assert.True(SetWindowPos(auxiliaryOnTop ? auxiliary : main, IntPtr.Zero,
                0, 0, 0, 0, 0x0013)); // NOMOVE | NOSIZE | NOACTIVATE, HWND_TOP
            Assert.True(IsWindowVisible(auxiliary));

            var titles = ProcessCollector.GetTopLevelWindowTitles();

            Assert.Equal(title, titles[Environment.ProcessId]);
        }
        finally
        {
            DestroyWindow(auxiliary);
            DestroyWindow(main);
        }
    }

    [Fact]
    public void WindowTitles_DoNotReportUiForTauriEventTargetAlone()
    {
        var auxiliary = CreateWindow("me.cybergems.cyberpaste-siw", TauriExtendedStyle);
        try
        {
            Assert.True(IsWindowVisible(auxiliary));
            Assert.DoesNotContain(Environment.ProcessId, ProcessCollector.GetTopLevelWindowTitles().Keys);
        }
        finally
        {
            DestroyWindow(auxiliary);
        }
    }

    [Fact]
    public void WindowTitles_PreferRegularWindowOverToolPanel()
    {
        var main = CreateWindow("CyberNotes", 0);
        var panel = CreateWindow("Quick note", WsExToolWindow);
        try
        {
            Assert.True(SetWindowPos(panel, IntPtr.Zero, 0, 0, 0, 0, 0x0013));
            Assert.Equal("CyberNotes", ProcessCollector.GetTopLevelWindowTitles()[Environment.ProcessId]);
        }
        finally
        {
            DestroyWindow(panel);
            DestroyWindow(main);
        }
    }

    [Fact]
    public void WindowTitles_PreferMainWindowOverOwnedDialog()
    {
        var main = CreateWindow("CyberNotes", 0);
        var dialog = CreateWindow("Settings", 0, main);
        try
        {
            Assert.Equal("CyberNotes", ProcessCollector.GetTopLevelWindowTitles()[Environment.ProcessId]);
        }
        finally
        {
            DestroyWindow(dialog);
            DestroyWindow(main);
        }
    }

    private static IntPtr CreateWindow(string title, uint extendedStyle, IntPtr owner = default)
    {
        // STATIC is a built-in Win32 class. Zero-sized windows exercise real
        // enumeration/styles without displaying test content on the desktop.
        var handle = CreateWindowEx(extendedStyle, "STATIC", title, WsVisible | WsPopup,
            0, 0, 0, 0, owner, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        Assert.NotEqual(IntPtr.Zero, handle);
        return handle;
    }

    [DllImport("user32.dll", EntryPoint = "CreateWindowExW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern IntPtr CreateWindowEx(uint extendedStyle, string className, string title,
        uint style, int x, int y, int width, int height, IntPtr parent, IntPtr menu,
        IntPtr instance, IntPtr parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyWindow(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter,
        int x, int y, int width, int height, uint flags);
}
