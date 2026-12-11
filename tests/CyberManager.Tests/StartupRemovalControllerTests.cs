using CyberManager.Common.Models;
using CyberManager.Core.Engine;
using Microsoft.Win32;
using Xunit;

namespace CyberManager.Tests;

public sealed class StartupRemovalControllerTests : IDisposable
{
    private readonly string _keyPath = @"Software\CyberGems\CyberManager.Tests\Removal-" + Guid.NewGuid().ToString("N");
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "cybermanager-removal-" + Guid.NewGuid().ToString("N"));
    private readonly string _target = Path.Combine(Path.GetTempPath(), "cybermanager-absent-" + Guid.NewGuid().ToString("N") + ".exe");
    private StartupRemovalController Controller => new(_directory, _keyPath, RegistryHive.CurrentUser);

    [Theory]
    [InlineData(StartupEntrySource.RegistryUser)]
    [InlineData(StartupEntrySource.RegistryMachine)]
    [InlineData(StartupEntrySource.RegistryMachine32)]
    public void RemovalAndUndoSurviveANewControllerAndPreserveTheExactCommand(StartupEntrySource source)
    {
        var entry = Register("CyberGems.Sample", source);
        Assert.True(Controller.Remove(entry).Success);
        Assert.Null(Read(entry));
        var undo = Controller.GetLastRemoval();
        Assert.NotNull(undo);
        Assert.Equal(entry.Name, undo.Name);
        var result = Controller.UndoRemoval(undo.Id);
        Assert.True(result.Success, result.StatusKey);
        Assert.Equal(entry.Command, Read(entry));
        Assert.Null(Controller.GetLastRemoval());
    }

    [Fact]
    public void ExpandedStringsRestoreTheOriginalUnexpandedValueAndKind()
    {
        const string name = "CyberGems.Expandable";
        var raw = "\"%TEMP%\\cybermanager-absent-" + Guid.NewGuid().ToString("N") + ".exe\" --startup";
        using var key = Registry.CurrentUser.CreateSubKey(_keyPath);
        key.SetValue(name, raw, RegistryValueKind.ExpandString);
        var entry = new StartupAppInfo(name, "", Environment.ExpandEnvironmentVariables(raw), StartupEntrySource.RegistryUser, false, "Run", name);
        Assert.True(Controller.Remove(entry).Success);
        Assert.True(Controller.UndoRemoval(Controller.GetLastRemoval()!.Id).Success);
        Assert.Equal(raw, key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames));
        Assert.Equal(RegistryValueKind.ExpandString, key.GetValueKind(name));
    }

    [Fact]
    public void BackupFailureLeavesTheRegistrationUntouched()
    {
        var entry = Register("CyberGems.NoBackup");
        File.WriteAllText(_directory, "not a directory");
        var result = Controller.Remove(entry);
        Assert.False(result.Success);
        Assert.Equal("StartupRemoveBackupFailed", result.StatusKey);
        Assert.Equal(entry.Command, Read(entry));
    }

    [Fact]
    public void TargetReturningBeforeRemovalKeepsTheEntry()
    {
        var entry = Register("CyberGems.Returned");
        File.WriteAllText(_target, "sample");
        var result = Controller.Remove(entry);
        Assert.False(result.Success);
        Assert.Equal("StartupRemoveNotMissing", result.StatusKey);
        Assert.Equal(entry.Command, Read(entry));
    }

    [Fact]
    public void ChangedRegistrationIsNotRemoved()
    {
        var entry = Register("CyberGems.Changed");
        using var key = Registry.CurrentUser.CreateSubKey(_keyPath);
        key.SetValue(entry.ApprovalValueName, "changed-command.exe", RegistryValueKind.String);
        Assert.Equal("StartupRemoveChanged", Controller.Remove(entry).StatusKey);
        Assert.Equal("changed-command.exe", Read(entry));
    }

    [Fact]
    public void UndoDoesNotOverwriteARecreatedEntryOrRestoreADifferentEntry()
    {
        var first = Register("CyberGems.First");
        Assert.True(Controller.Remove(first).Success);
        var second = Register("CyberGems.Second");
        Assert.True(Controller.Remove(second).Success);
        var selectedUndo = Controller.GetLastRemoval()!;
        using var key = Registry.CurrentUser.CreateSubKey(_keyPath);
        key.SetValue(second.ApprovalValueName, "replacement.exe", RegistryValueKind.String);
        var result = Controller.UndoRemoval(selectedUndo.Id);
        Assert.False(result.Success);
        Assert.Equal("StartupRemoveUndoConflict", result.StatusKey);
        Assert.Equal("replacement.exe", Read(second));
        Assert.Null(Read(first));
    }

    [Fact]
    public void MultipleRemovalsCanBeUndoneInReverseOrder()
    {
        var first = Register("CyberGems.First");
        var second = Register("CyberGems.Second");
        Assert.True(Controller.Remove(first).Success);
        Assert.True(Controller.Remove(second).Success);
        Assert.Equal(second.Name, Controller.GetLastRemoval()!.Name);
        Assert.True(Controller.UndoRemoval(Controller.GetLastRemoval()!.Id).Success);
        Assert.Equal(first.Name, Controller.GetLastRemoval()!.Name);
        Assert.True(Controller.UndoRemoval(Controller.GetLastRemoval()!.Id).Success);
        Assert.Equal(first.Command, Read(first));
        Assert.Equal(second.Command, Read(second));
    }

    [Fact]
    public void InterruptedBackupDoesNotHideAUsableUndo()
    {
        var entry = Register("CyberGems.Interrupted");
        Assert.True(Controller.Remove(entry).Success);
        File.WriteAllText(Path.Combine(_directory, Guid.NewGuid().ToString("N") + ".json"), "{unfinished");
        Assert.Equal(entry.Name, Controller.GetLastRemoval()!.Name);
        Assert.True(Controller.UndoRemoval(Controller.GetLastRemoval()!.Id).Success);
    }

    [Fact]
    public void MissingUndoAndUnsupportedSourcesLeaveTheRegistryUntouched()
    {
        Assert.Equal("StartupRemoveUndoNothing", Controller.UndoRemoval(Guid.NewGuid()).StatusKey);
        var entry = Register("CyberGems.Unsupported");
        Assert.False(Controller.Remove(entry with { Source = StartupEntrySource.StartupFolderUser }).Success);
        Assert.Equal(entry.Command, Read(entry));
    }

    [Theory]
    [InlineData(StartupEntrySource.RegistryUser, RegistryHive.CurrentUser, RegistryView.Registry64)]
    [InlineData(StartupEntrySource.RegistryMachine, RegistryHive.LocalMachine, RegistryView.Registry64)]
    [InlineData(StartupEntrySource.RegistryMachine32, RegistryHive.LocalMachine, RegistryView.Registry32)]
    public void EachRegistrationUsesItsOriginalHiveAndView(StartupEntrySource source, RegistryHive hive, RegistryView view)
    {
        Assert.Equal((hive, view), StartupRemovalController.Location(source));
    }

    private StartupAppInfo Register(string name, StartupEntrySource source = StartupEntrySource.RegistryUser)
    {
        var command = "\"" + _target + "\" --startup --sample";
        var (_, view) = StartupRemovalController.Location(source);
        using var root = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, view);
        using var key = root.CreateSubKey(_keyPath);
        key.SetValue(name, command, RegistryValueKind.String);
        return new StartupAppInfo(name, "", command, source, true, source == StartupEntrySource.RegistryMachine32 ? "Run32" : "Run", name)
        { MissingTargetPath = _target };
    }

    private string? Read(StartupAppInfo entry)
    {
        var (_, view) = StartupRemovalController.Location(entry.Source);
        using var root = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, view);
        using var key = root.OpenSubKey(_keyPath);
        return key?.GetValue(entry.ApprovalValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
    }

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_keyPath, throwOnMissingSubKey: false);
        if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
        else if (File.Exists(_directory)) File.Delete(_directory);
        File.Delete(_target);
    }
}
