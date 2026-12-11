using CyberManager.Core.Engine;
using Xunit;

namespace CyberManager.Tests;

public class StartupTargetAvailabilityTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConfirmsOnlyMissingFilesOrDirectories(bool missingDirectory)
    {
        const string command = "\"C:\\CyberGems Samples\\missing.exe\" --startup";
        var path = StartupAppsCollector.FindMissingTarget(command, _ =>
            throw (missingDirectory ? new DirectoryNotFoundException() : new FileNotFoundException()));
        Assert.Equal(@"C:\CyberGems Samples\missing.exe", path);
    }

    [Fact]
    public void ExistingFileHasNoWarning()
    {
        Assert.Null(StartupAppsCollector.FindMissingTarget(@"C:\CyberGems Samples\present.exe --startup", _ => FileAttributes.Normal));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AccessAndIoErrorsDoNotClaimTheFileIsMissing(bool denied)
    {
        Assert.Null(StartupAppsCollector.FindMissingTarget(@"C:\CyberGems Samples\unknown.exe", _ =>
            throw (denied ? new UnauthorizedAccessException() : new IOException())));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("rundll32.exe example.dll,Entry")]
    [InlineData("relative\\tool.exe --startup")]
    public void UnresolvedCommandsDoNotProbeAnAssumedPath(string? command)
    {
        Assert.Null(StartupAppsCollector.FindMissingTarget(command, _ => throw new InvalidOperationException("No absolute target to inspect.")));
    }

    [Fact]
    public void ActualFileAvailabilityIsRefreshedAfterRemoval()
    {
        var path = Path.GetTempFileName();
        try
        {
            Assert.Null(StartupAppsCollector.FindMissingTarget($"\"{path}\""));
            File.Delete(path);
            Assert.Equal(path, StartupAppsCollector.FindMissingTarget($"\"{path}\""));
        }
        finally { File.Delete(path); }
    }
}
