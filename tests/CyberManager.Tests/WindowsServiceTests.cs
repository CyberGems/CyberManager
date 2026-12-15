using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using CyberManager.Core.Services;
using Xunit;

namespace CyberManager.Tests;

public class WindowsServiceTests
{
    [Fact]
    public void NativeSnapshotAndDetailsAreReadableWithoutChangingAnyService()
    {
        var source = new WindowsServiceSource();
        var entries = source.Collect();
        Assert.NotEmpty(entries);
        Assert.Equal(entries.Count, entries.Select(entry => entry.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(entries, entry => { Assert.True(Enum.IsDefined(entry.State)); Assert.False(string.IsNullOrWhiteSpace(entry.Name)); });
        Assert.Contains(entries, entry => entry.StartType is 2 or 3 or 4);
        var service = entries.First(entry => entry.Name.Equals("EventLog", StringComparison.OrdinalIgnoreCase));
        Assert.True(Enum.IsDefined(source.GetStatus(service.Name).State));
        var details = source.GetDetails(service.Name);
        Assert.False(string.IsNullOrWhiteSpace(details.BinaryPath));
        Assert.False(string.IsNullOrWhiteSpace(details.Account));
        Assert.NotEmpty(source.Collect());
    }
    [Theory]
    [InlineData(ServiceAction.Start, ServiceState.Stopped, ServiceState.Running)]
    [InlineData(ServiceAction.Stop, ServiceState.Running, ServiceState.Stopped)]
    [InlineData(ServiceAction.Restart, ServiceState.Running, ServiceState.Running)]
    public async Task ActionsWaitForWindowsAndRestartStopsBeforeStarting(ServiceAction action, ServiceState initial, ServiceState expected)
    {
        var source = new FakeServiceSource { State = initial };
        await new ServiceActionController(source).ExecuteAsync("CyberGemsTest", action);
        Assert.Equal(expected, source.State);
        Assert.Equal(action == ServiceAction.Restart ? [ServiceAction.Stop, ServiceAction.Start] : new[] { action }, source.Commands);
    }
    [Theory]
    [InlineData(ServiceAction.Stop)]
    [InlineData(ServiceAction.Restart)]
    public async Task ActiveDependentsPreventEveryCommand(ServiceAction action)
    {
        var source = new FakeServiceSource { Dependents = ["CyberGemsDependent"] };
        var error = await Assert.ThrowsAsync<ServiceDependentsException>(() => new ServiceActionController(source).ExecuteAsync("CyberGemsTest", action));
        Assert.Equal("CyberGemsDependent", Assert.Single(error.Names));
        Assert.Empty(source.Commands);
    }
    [Fact]
    public async Task AccessDeniedIsReturnedWithoutImplicitElevationOrRetry()
    {
        var source = new FakeServiceSource { Denied = true };
        var error = await Assert.ThrowsAsync<Win32Exception>(() => new ServiceActionController(source).ExecuteAsync("CyberGemsTest", ServiceAction.Stop));
        Assert.Equal(5, error.NativeErrorCode);
        Assert.Empty(source.Commands);
    }
    [Theory]
    [InlineData(ServiceState.StartPending)]
    [InlineData(ServiceState.StopPending)]
    [InlineData(ServiceState.PausePending)]
    [InlineData(ServiceState.ContinuePending)]
    public async Task PendingServicesCannotAcceptAnotherAction(ServiceState state)
    {
        var source = new FakeServiceSource { State = state };
        await Assert.ThrowsAsync<Win32Exception>(() => new ServiceActionController(source).ExecuteAsync("CyberGemsTest", ServiceAction.Restart));
        Assert.Empty(source.Commands);
    }
    [Fact]
    public async Task AnUnconfirmedStateTimesOutInsteadOfReportingSuccess()
    {
        var source = new FakeServiceSource { Stuck = true };
        var controller = new ServiceActionController(source) { WaitLimit = TimeSpan.FromMilliseconds(20), PollInterval = TimeSpan.FromMilliseconds(1) };
        await Assert.ThrowsAsync<TimeoutException>(() => controller.ExecuteAsync("CyberGemsTest", ServiceAction.Stop));
    }
    [Fact]
    public async Task HelperPayloadRunsInWindowsPowerShellAndReturnsTheNativeErrorForAnAbsentService()
    {
        var name = "CyberGemsQaMissing_" + (char)34 + (char)39 + (char)0x2019 + ";$x_" + Guid.NewGuid().ToString("N");
        var script = ServiceActionController.BuildElevatedScript(name, ServiceAction.Stop);
        var info = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe"))
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
        info.ArgumentList.Add("-NoProfile"); info.ArgumentList.Add("-NonInteractive"); info.ArgumentList.Add("-EncodedCommand");
        info.ArgumentList.Add(Convert.ToBase64String(Encoding.Unicode.GetBytes(script)));
        using var process = Process.Start(info)!;
        var errors = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(30));
        Assert.True(process.ExitCode == 1060, $"Expected SCM service-not-found, got {process.ExitCode}: {await errors}");
    }
    [Fact]
    public void ElevatedCommandUsesAnExactLiteralAndNeverCascadesStops()
    {
        var script = ServiceActionController.BuildElevatedScript("Cyber'Gems;$x", ServiceAction.Restart);
        Assert.Contains(Convert.ToBase64String(Encoding.Unicode.GetBytes("Cyber'Gems;$x")), script, StringComparison.Ordinal);
        Assert.DoesNotContain("Cyber'Gems;$x", script, StringComparison.Ordinal);
        Assert.DoesNotContain("sc.exe", script, StringComparison.Ordinal);
        Assert.DoesNotContain("Stop-Service", script, StringComparison.Ordinal);
        Assert.DoesNotContain(".Stop(", script, StringComparison.Ordinal);
        Assert.True(script.IndexOf("Invoke-ServiceCommand 'stop'", StringComparison.Ordinal) < script.IndexOf("Invoke-ServiceCommand 'start'", StringComparison.Ordinal));
        Assert.Contains("exit 1460", script, StringComparison.Ordinal);
    }
}

internal sealed class FakeServiceSource : IWindowsServiceSource
{
    public string DisplayName { get; init; } = "CyberGems Test Service";
    public ServiceState State { get; set; } = ServiceState.Running;
    public string[] Dependents { get; init; } = [];
    public bool Denied { get; init; }
    public bool Stuck { get; init; }
    public List<ServiceAction> Commands { get; } = [];
    private int _pendingReads;
    public int Collections { get; private set; }
    public IReadOnlyList<WindowsServiceEntry> Collect() { Collections++; return [Entry()]; }
    private WindowsServiceEntry Entry() => new("CyberGemsTest", DisplayName, State, State == ServiceState.Stopped ? 0 : 1234, true, 3, false, "CyberGems service test data");
    public WindowsServiceDetails GetDetails(string name)
    {
        if (Denied) throw new Win32Exception(5);
        return new("CyberGems.exe", "LocalSystem", [], Dependents);
    }
    public WindowsServiceEntry GetStatus(string name)
    {
        if (!Stuck && _pendingReads > 0 && --_pendingReads == 0) State = State == ServiceState.StartPending ? ServiceState.Running : ServiceState.Stopped;
        return Entry();
    }
    public void Send(string name, ServiceAction action)
    {
        if (Denied) throw new Win32Exception(5);
        Commands.Add(action); State = action == ServiceAction.Start ? ServiceState.StartPending : ServiceState.StopPending; _pendingReads = 2;
    }
}
