using System.Diagnostics;
using System.Text.Json;
using CyberManager.Common.Models;
using Microsoft.Win32;

namespace CyberManager.Core.Engine;

public sealed record StartupRemovalResult(bool Success, string StatusKey, string? Name = null);
public sealed record StartupRemovalUndo(Guid Id, string Name);

/// <summary>Removes obsolete Run registrations with persistent, non-overwriting undo.</summary>
public sealed class StartupRemovalController
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private readonly string _backupDirectory;
    private readonly string _runKeyPath;
    private readonly RegistryHive? _testHive;

    private sealed record Backup(Guid Id, DateTimeOffset Timestamp, StartupEntrySource Source,
        string ValueName, string Name, string Command, RegistryValueKind Kind);

    public StartupRemovalController() : this(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CyberManager", "startup-removals"), RunKeyPath) { }

    internal StartupRemovalController(string backupDirectory, string runKeyPath, RegistryHive? testHive = null)
    {
        _backupDirectory = backupDirectory;
        _runKeyPath = runKeyPath;
        _testHive = testHive;
    }

    public static bool SupportsRemoval(StartupEntrySource source) => source is
        StartupEntrySource.RegistryUser or StartupEntrySource.RegistryMachine or StartupEntrySource.RegistryMachine32;

    internal static (RegistryHive Hive, RegistryView View) Location(StartupEntrySource source) => source switch
    {
        StartupEntrySource.RegistryUser => (RegistryHive.CurrentUser, RegistryView.Registry64),
        StartupEntrySource.RegistryMachine => (RegistryHive.LocalMachine, RegistryView.Registry64),
        StartupEntrySource.RegistryMachine32 => (RegistryHive.LocalMachine, RegistryView.Registry32),
        _ => throw new ArgumentException("Unsupported startup registration source.", nameof(source))
    };

    private RegistryKey OpenBaseKey(StartupEntrySource source)
    {
        var (hive, view) = Location(source);
        return RegistryKey.OpenBaseKey(_testHive ?? hive, view);
    }

    public StartupRemovalUndo? GetLastRemoval() => FindLastRemoval() is { } backup ? new(backup.Id, backup.Name) : null;

    public StartupRemovalResult Remove(StartupAppInfo entry)
    {
        if (!SupportsRemoval(entry.Source) || string.IsNullOrWhiteSpace(entry.ApprovalValueName))
            return new(false, "StartupRemoveFailed");
        string? backupPath = null;
        try
        {
            using var root = OpenBaseKey(entry.Source);
            using var key = root.OpenSubKey(_runKeyPath, writable: true);
            if (key is null) return new(false, "StartupRemoveChanged");
            var raw = key.GetValue(entry.ApprovalValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
            if (raw is null) return new(false, "StartupRemoveChanged");
            var kind = key.GetValueKind(entry.ApprovalValueName);
            if (kind is not (RegistryValueKind.String or RegistryValueKind.ExpandString)) return new(false, "StartupRemoveChanged");
            var command = kind == RegistryValueKind.ExpandString ? Environment.ExpandEnvironmentVariables(raw) : raw;
            if (!string.Equals(command, entry.Command, StringComparison.Ordinal)) return new(false, "StartupRemoveChanged");
            if (StartupAppsCollector.FindMissingTarget(command) is null) return new(false, "StartupRemoveNotMissing");

            var timestamp = DateTimeOffset.UtcNow;
            if (FindLastRemoval() is { } previous && previous.Timestamp >= timestamp) timestamp = previous.Timestamp.AddTicks(1);
            var backup = new Backup(Guid.NewGuid(), timestamp, entry.Source,
                entry.ApprovalValueName, entry.Name, raw, kind);
            try
            {
                Directory.CreateDirectory(_backupDirectory);
                backupPath = BackupPath(backup);
                using var stream = new FileStream(backupPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                JsonSerializer.Serialize(stream, backup);
                stream.Flush(flushToDisk: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine($"Startup removal backup failed: {ex}");
                return new(false, "StartupRemoveBackupFailed");
            }

            // Re-read after the backup so a registration changed in the meantime is preserved.
            if (!Equals(key.GetValue(entry.ApprovalValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames), raw) ||
                key.GetValueKind(entry.ApprovalValueName) != kind)
                return new(false, "StartupRemoveChanged");
            if (StartupAppsCollector.FindMissingTarget(command) is null) return new(false, "StartupRemoveNotMissing");
            key.DeleteValue(entry.ApprovalValueName, throwOnMissingValue: true);
            return new(true, "StartupRemoveDone", entry.Name);
        }
        catch (UnauthorizedAccessException) { return new(false, "StartupRemoveAccessDenied"); }
        catch (System.Security.SecurityException) { return new(false, "StartupRemoveAccessDenied"); }
        catch (Exception ex) when (ex is IOException or ArgumentException)
        {
            Debug.WriteLine($"Startup registration removal failed: {ex}");
            return new(false, "StartupRemoveFailed");
        }
        // Backups are retained if deletion fails. Undo ignores records whose registration still exists.
    }

    public StartupRemovalResult UndoRemoval(Guid id)
    {
        var backup = ReadBackup(Path.Combine(_backupDirectory, id.ToString("N") + ".json"));
        if (backup is null) return new(false, "StartupRemoveUndoNothing");
        try
        {
            using var root = OpenBaseKey(backup.Source);
            using var key = root.CreateSubKey(_runKeyPath, writable: true);
            if (key is null) return new(false, "StartupRemoveUndoFailed");
            if (key.GetValueNames().Contains(backup.ValueName, StringComparer.OrdinalIgnoreCase))
                return new(false, "StartupRemoveUndoConflict");
            key.SetValue(backup.ValueName, backup.Command, backup.Kind);
            // The original StartupApproved value was never changed, so its enabled state survives.
            try { File.Delete(BackupPath(backup)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine($"Restored startup backup could not be removed: {ex}");
            }
            return new(true, "StartupRemoveUndoDone", backup.Name);
        }
        catch (UnauthorizedAccessException) { return new(false, "StartupRemoveAccessDenied"); }
        catch (System.Security.SecurityException) { return new(false, "StartupRemoveAccessDenied"); }
        catch (Exception ex) when (ex is IOException or ArgumentException)
        {
            Debug.WriteLine($"Startup registration restore failed: {ex}");
            return new(false, "StartupRemoveUndoFailed");
        }
    }

    private string BackupPath(Backup backup) => Path.Combine(_backupDirectory, backup.Id.ToString("N") + ".json");

    private static Backup? ReadBackup(string path)
    {
        try
        {
            var backup = JsonSerializer.Deserialize<Backup>(File.ReadAllText(path));
            return backup is not null && SupportsRemoval(backup.Source) && !string.IsNullOrWhiteSpace(backup.ValueName) && !string.IsNullOrWhiteSpace(backup.Name) && !string.IsNullOrWhiteSpace(backup.Command) &&
                backup.Kind is RegistryValueKind.String or RegistryValueKind.ExpandString &&
                string.Equals(Path.GetFileName(path), backup.Id.ToString("N") + ".json", StringComparison.OrdinalIgnoreCase)
                ? backup : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Debug.WriteLine($"Startup removal backup could not be read: {ex}");
            return null;
        }
    }
    private Backup? FindLastRemoval()
    {
        try
        {
            if (!Directory.Exists(_backupDirectory)) return null;
            var backups = new List<Backup>();
            foreach (var path in Directory.EnumerateFiles(_backupDirectory, "*.json"))
            {
                try
                {
                    var backup = ReadBackup(path);
                    if (backup is null) continue;
                    backups.Add(backup);
                }
                catch (JsonException) { /* An interrupted backup does not hide other undo records. */ }
            }
            foreach (var backup in backups.OrderByDescending(item => item.Timestamp))
            {
                using var root = OpenBaseKey(backup.Source);
                using var key = root.OpenSubKey(_runKeyPath);
                if (key?.GetValueNames().Contains(backup.ValueName, StringComparer.OrdinalIgnoreCase) != true) return backup;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Debug.WriteLine($"Startup removal backups could not be read: {ex}");
        }
        return null;
    }
}
