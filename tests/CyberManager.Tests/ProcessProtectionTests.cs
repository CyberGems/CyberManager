using CyberManager.Common.Models;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

public class ProcessProtectionTests
{
    [Theory]
    [InlineData(0, "System Idle Process", true)]
    [InlineData(4, "System", true)]
    [InlineData(512, "csrss.exe", true)]
    [InlineData(512, "CSRSS", true)]
    [InlineData(600, "lsass.exe", true)]
    [InlineData(700, "services.exe", true)]
    [InlineData(800, "smss.exe", true)]
    [InlineData(900, "wininit.exe", true)]
    [InlineData(1000, "explorer.exe", false)]
    [InlineData(1000, "csrss-helper.exe", false)]
    [InlineData(1000, "", false)]
    public void ProtectedNamesMatchTheCoreWindowsProcessesOnly(int pid, string name, bool expected) =>
        Assert.Equal(expected, ProcessProtection.IsProtected(pid, name));

    [Fact]
    public void PolicyBlocksProtectedProcessesAndGroupsContainingThem()
    {
        var protectedProcess = new ProcessInfo { Pid = 600, Name = "lsass.exe" };
        Assert.False(ProcessCommandPolicy.IncludesCurrentProcess(protectedProcess));
        Assert.True(ProcessCommandPolicy.IsProtectedSystemProcess(protectedProcess));
        Assert.True(ProcessCommandPolicy.BlocksAction(protectedProcess));

        var group = new ProcessInfo
        {
            Pid = 42,
            Name = "Sample.exe",
            IsGroupParent = true,
            Children = [new ProcessInfo { Pid = 43, Name = "csrss.exe", ParentPid = 42 }]
        };
        Assert.True(ProcessCommandPolicy.IsProtectedSystemProcess(group));
        Assert.True(ProcessCommandPolicy.BlocksAction(group));

        var ordinary = new ProcessInfo { Pid = 1000, Name = "notepad.exe" };
        Assert.False(ProcessCommandPolicy.IsProtectedSystemProcess(ordinary));
        Assert.False(ProcessCommandPolicy.BlocksAction(ordinary));
    }
}
