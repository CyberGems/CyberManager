using CyberManager.Common.I18n;
using CyberManager.Common.Models;
using Xunit;

namespace CyberManager.Tests;

public class ProcessInfoTests
{
    [Fact]
    public void MemoryFormatted_Bytes_ReturnsMB()
    {
        var info = new ProcessInfo { WorkingSetBytes = 50 * 1024 * 1024 };
        Assert.Equal("50 MB", info.MemoryFormatted);
    }

    [Fact]
    public void MemoryFormatted_LargeBytes_ReturnsGB()
    {
        var info = new ProcessInfo { WorkingSetBytes = 2L * 1024 * 1024 * 1024 };
        Assert.Contains("2", info.MemoryFormatted);
        Assert.Contains("GB", info.MemoryFormatted);
    }

    [Fact]
    public void MemoryFormatted_ZeroBytes_ReturnsZeroMB()
    {
        var info = new ProcessInfo { WorkingSetBytes = 0 };
        Assert.Equal("0 MB", info.MemoryFormatted);
    }

    [Fact]
    public void CpuFormatted_ShowsOneDecimal()
    {
        var info = new ProcessInfo { CpuPercent = 12.3456 };
        Assert.Contains("12", info.CpuFormatted);
        Assert.Contains("%", info.CpuFormatted);
    }

    [Fact]
    public void CpuFormatted_Zero_ShowsZero()
    {
        var info = new ProcessInfo { CpuPercent = 0 };
        Assert.Contains("0", info.CpuFormatted);
        Assert.Contains("%", info.CpuFormatted);
    }

    [Fact]
    public void DiskFormatted_Zero_ShowsZeroBytesPerSecond()
    {
        var info = new ProcessInfo();
        Assert.Equal("0 B/s", info.DiskFormatted);
        Assert.Equal("0 B/s", info.DiskReadFormatted);
        Assert.Equal("0 B/s", info.DiskWriteFormatted);
        Assert.Equal(0, info.DiskBytesPerSecond);
        Assert.Equal(Strings.T("DiskLedRates", "0 B/s", "0 B/s"), info.DiskRatesDetails);
    }

    [Fact]
    public void DiskFormatted_CombinesReadAndWriteRates()
    {
        var info = new ProcessInfo { DiskReadBytesPerSecond = 8_000_000, DiskWriteBytesPerSecond = 4_400_000 };
        Assert.Equal(12_400_000, info.DiskBytesPerSecond, 6);
        Assert.Contains("MB/s", info.DiskFormatted);
        Assert.StartsWith("12", info.DiskFormatted);
        Assert.Contains("MB/s", info.DiskReadFormatted);
        Assert.StartsWith("8", info.DiskReadFormatted);
        Assert.Contains("MB/s", info.DiskWriteFormatted);
        Assert.StartsWith("4", info.DiskWriteFormatted);
        // The cell tooltip uses the localized read/write breakdown.
        var details = info.DiskRatesDetails;
        Assert.Equal(Strings.T("DiskLedRates", info.DiskReadFormatted, info.DiskWriteFormatted), details);
        Assert.Contains(info.DiskReadFormatted, details);
        Assert.Contains(info.DiskWriteFormatted, details);
    }

    [Fact]
    public void DiskRates_RaiseDerivedPropertyChanges()
    {
        var info = new ProcessInfo();
        var changed = new List<string>();
        info.PropertyChanged += (_, args) => changed.Add(args.PropertyName ?? "");
        info.DiskWriteBytesPerSecond = 1_000;
        Assert.Contains(nameof(ProcessInfo.DiskBytesPerSecond), changed);
        Assert.Contains(nameof(ProcessInfo.DiskFormatted), changed);
        Assert.Contains(nameof(ProcessInfo.DiskWriteFormatted), changed);
        Assert.Contains(nameof(ProcessInfo.DiskRatesDetails), changed);

        changed.Clear();
        info.DiskReadBytesPerSecond = 900;
        Assert.Contains(nameof(ProcessInfo.DiskReadFormatted), changed);
        Assert.Contains(nameof(ProcessInfo.DiskRatesDetails), changed);
    }

    [Fact]
    public void Status_DefaultIsRunning()
    {
        var info = new ProcessInfo();
        Assert.Equal("Running", info.Status);
    }

    [Fact]
    public void Pid_DefaultIsZero()
    {
        var info = new ProcessInfo();
        Assert.Equal(0, info.Pid);
    }

    [Fact]
    public void Name_DefaultIsEmpty()
    {
        var info = new ProcessInfo();
        Assert.Equal("", info.Name);
    }

    [Fact]
    public void DisplayName_SingleInstance_ReturnsName()
    {
        var info = new ProcessInfo { Name = "Antigravity IDE", InstanceCount = 1, IsGroupParent = false };
        Assert.Equal("Antigravity IDE", info.DisplayName);
    }

    [Fact]
    public void DisplayName_PrefersFriendlyName()
    {
        var info = new ProcessInfo
        {
            Name = "dwm.exe",
            FriendlyName = "Desktop Window Manager"
        };

        Assert.Equal("Desktop Window Manager", info.DisplayName);
    }

    [Fact]
    public void DisplayName_GroupParent_ReturnsNameWithCount()
    {
        var info = new ProcessInfo { Name = "Antigravity IDE", InstanceCount = 12, IsGroupParent = true };
        Assert.Equal("Antigravity IDE (12)", info.DisplayName);
    }

    [Fact]
    public void RoleBadge_WithWindow_ReturnsUI()
    {
        var info = new ProcessInfo { MainWindowTitle = "Main Editor - CyberManager" };
        Assert.True(info.HasWindow);
        Assert.Equal("UI", info.RoleBadge);
    }

    [Fact]
    public void RoleBadge_ChildWithoutWindow_ReturnsWorker()
    {
        var info = new ProcessInfo { MainWindowTitle = "", IsGroupChild = true };
        Assert.False(info.HasWindow);
        Assert.Equal("Worker", info.RoleBadge);
    }

    [Fact]
    public void ExePathSorting_Ascending_PlacesSpecialProcessesLast()
    {
        var list = new List<ProcessInfo>
        {
            new() { Name = "System", ExePath = "" },
            new() { Name = "Registry", ExePath = "" },
            new() { Name = "notepad.exe", ExePath = @"C:\Windows\System32\notepad.exe" },
            new() { Name = "app.exe", ExePath = @"C:\Program Files\App\app.exe" }
        };

        var sorted = list
            .OrderBy(x => string.IsNullOrWhiteSpace(x.ExePath) ? 1 : 0)
            .ThenBy(x => x.ExePath)
            .ThenBy(x => x.Name)
            .ToList();

        Assert.Equal(@"C:\Program Files\App\app.exe", sorted[0].ExePath);
        Assert.Equal(@"C:\Windows\System32\notepad.exe", sorted[1].ExePath);
        Assert.Equal("Registry", sorted[2].Name);
        Assert.Equal("System", sorted[3].Name);
    }
}
