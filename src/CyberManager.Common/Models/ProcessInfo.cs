using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using CyberManager.Common.I18n;

namespace CyberManager.Common.Models;

public sealed class ProcessInfo : INotifyPropertyChanged
{
    private int _pid;
    private int _parentPid;
    private string _name = "";
    private string _friendlyName = "";
    private string _exePath = "";
    private string _userName = "";
    private string _status = "Running";
    private double _cpuPercent;
    private GpuUsage? _gpuUsage;
    private long _workingSetBytes;
    private long _privateBytes;
    private double _diskReadBytesPerSecond;
    private double _diskWriteBytesPerSecond;
    private int _threadCount;
    private DateTime _startTime;
    private long _cpuTimeTicks;
    private ProcessPriorityClass _priority;
    private string _mainWindowTitle = "";
    private bool _isGroupParent;
    private bool _isGroupChild;
    private bool _isExpanded;
    private int _instanceCount = 1;
    private List<ProcessInfo> _children = new();
    private bool _dimWhenSuspended;
    private bool _isContextTarget;
    private bool _isNewlyCreated;
    private bool _isTerminating;

    public int Pid
    {
        get => _pid;
        set
        {
            if (Set(ref _pid, value)) OnPropertyChanged(nameof(IsSystemProcess));
        }
    }
    public int ParentPid { get => _parentPid; set => Set(ref _parentPid, value); }
    public string Name
    {
        get => _name;
        set
        {
            if (Set(ref _name, value)) OnPropertyChanged(nameof(DisplayName));
        }
    }

    public string FriendlyName
    {
        get => string.IsNullOrWhiteSpace(_friendlyName) ? _name : _friendlyName;
        set
        {
            if (Set(ref _friendlyName, value)) OnPropertyChanged(nameof(DisplayName));
        }
    }

    public string ExePath
    {
        get => _exePath;
        set
        {
            if (Set(ref _exePath, value)) OnPropertyChanged(nameof(IsSystemProcess));
        }
    }
    public string UserName
    {
        get => _userName;
        set
        {
            if (Set(ref _userName, value))
            {
                OnPropertyChanged(nameof(UserShortName));
                OnPropertyChanged(nameof(IsSystemAccount));
            }
        }
    }

    public bool IsSystemAccount => ProcessAccountIdentity.IsLocalSystem(_userName);

    public string UserShortName
    {
        get
        {
            if (string.IsNullOrWhiteSpace(_userName)) return "";
            var slash = _userName.LastIndexOf('\\');
            return slash >= 0 && slash < _userName.Length - 1 ? _userName.Substring(slash + 1) : _userName;
        }
    }
    public string Status
    {
        get => _status;
        set
        {
            if (Set(ref _status, value)) OnPropertyChanged(nameof(StatusFormatted));
        }
    }

    public string StatusFormatted => Strings.T(string.IsNullOrEmpty(_status) ? "Running" : _status);

    public double CpuPercent
    {
        get => _cpuPercent;
        set
        {
            if (Set(ref _cpuPercent, value)) OnPropertyChanged(nameof(CpuFormatted));
        }
    }

    public long WorkingSetBytes
    {
        get => _workingSetBytes;
        set
        {
            if (Set(ref _workingSetBytes, value)) OnPropertyChanged(nameof(MemoryFormatted));
        }
    }

    public GpuUsage? GpuUsage
    {
        get => _gpuUsage;
        set
        {
            var previous = _gpuUsage;
            _gpuUsage = value;
            if (previous?.Percent != value?.Percent)
            {
                OnPropertyChanged(nameof(GpuPercent));
                OnPropertyChanged(nameof(GpuFormatted));
            }
            if (previous?.BusiestEngine != value?.BusiestEngine)
            {
                OnPropertyChanged(nameof(GpuEngineFormatted));
                OnPropertyChanged(nameof(GpuEngineDetails));
            }
        }
    }
    public double? GpuPercent => GpuUsage?.Percent;
    public string GpuFormatted => GpuPercent is { } value ? value.ToString("F1", CultureInfo.CurrentCulture) + "%" : "—";
    public string GpuEngineFormatted => GpuUsage?.BusiestEngine?.Kind ?? "—";
    public string? GpuEngineDetails => GpuUsage?.BusiestEngine is { } engine
        ? Strings.T("GpuEngineDetails", engine.Adapter, engine.PhysicalAdapter, engine.Engine) : null;

    public long PrivateBytes { get => _privateBytes; set => Set(ref _privateBytes, value); }
    public int ThreadCount { get => _threadCount; set => Set(ref _threadCount, value); }
    public DateTime StartTime { get => _startTime; set => Set(ref _startTime, value); }
    public long CpuTimeTicks { get => _cpuTimeTicks; set => Set(ref _cpuTimeTicks, value); }

    /// <summary>Raw read bytes the process transferred, straight from the NT process snapshot.</summary>
    public long DiskReadTotalBytes { get; set; }
    /// <summary>Raw written bytes the process transferred, straight from the NT process snapshot.</summary>
    public long DiskWriteTotalBytes { get; set; }

    public double DiskReadBytesPerSecond
    {
        get => _diskReadBytesPerSecond;
        set
        {
            if (Set(ref _diskReadBytesPerSecond, value))
            {
                OnPropertyChanged(nameof(DiskBytesPerSecond));
                OnPropertyChanged(nameof(DiskReadFormatted));
                OnPropertyChanged(nameof(DiskFormatted));
                OnPropertyChanged(nameof(DiskRatesDetails));
            }
        }
    }

    public double DiskWriteBytesPerSecond
    {
        get => _diskWriteBytesPerSecond;
        set
        {
            if (Set(ref _diskWriteBytesPerSecond, value))
            {
                OnPropertyChanged(nameof(DiskBytesPerSecond));
                OnPropertyChanged(nameof(DiskWriteFormatted));
                OnPropertyChanged(nameof(DiskFormatted));
                OnPropertyChanged(nameof(DiskRatesDetails));
            }
        }
    }

    /// <summary>Combined read and write throughput, the value both Disk columns show.</summary>
    public double DiskBytesPerSecond => _diskReadBytesPerSecond + _diskWriteBytesPerSecond;

    public ProcessPriorityClass Priority
    {
        get => _priority;
        set
        {
            if (Set(ref _priority, value)) OnPropertyChanged(nameof(PriorityFormatted));
        }
    }

    public string MainWindowTitle
    {
        get => _mainWindowTitle;
        set
        {
            if (Set(ref _mainWindowTitle, value))
            {
                OnPropertyChanged(nameof(HasWindow));
                OnPropertyChanged(nameof(RoleBadge));
            }
        }
    }

    public bool HasWindow => !string.IsNullOrWhiteSpace(MainWindowTitle);

    /// <summary>
    /// True when the process is an interactive application (it has a top-level window,
    /// or is a group parent whose children include a top-level window, or is the desktop shell).
    /// </summary>
    public bool IsApplication => HasWindow || (IsGroupParent && Children.Any(child => child.HasWindow)) || Name.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// True when the process belongs to the Windows system category (kernel idle/system
    /// tasks, driver backed components without an image path, or images under the Windows
    /// installation directory). See <see cref="ProcessClassifier"/> for the exact rules.
    /// </summary>
    public bool IsSystemProcess => ProcessClassifier.IsSystemProcess(this);

    public bool IsGroupParent
    {
        get => _isGroupParent;
        set
        {
            if (Set(ref _isGroupParent, value)) OnPropertyChanged(nameof(DisplayName));
        }
    }

    public bool IsGroupChild
    {
        get => _isGroupChild;
        set
        {
            if (Set(ref _isGroupChild, value)) OnPropertyChanged(nameof(RoleBadge));
        }
    }

    public bool IsExpanded { get => _isExpanded; set => Set(ref _isExpanded, value); }

    public int InstanceCount
    {
        get => _instanceCount;
        set
        {
            if (Set(ref _instanceCount, value)) OnPropertyChanged(nameof(DisplayName));
        }
    }

    public List<ProcessInfo> Children { get => _children; set => Set(ref _children, value); }

    public bool DimWhenSuspended { get => _dimWhenSuspended; set => Set(ref _dimWhenSuspended, value); }

    public bool IsContextTarget { get => _isContextTarget; set => Set(ref _isContextTarget, value); }
    public bool IsNewlyCreated { get => _isNewlyCreated; set => Set(ref _isNewlyCreated, value); }
    public bool IsTerminating { get => _isTerminating; set => Set(ref _isTerminating, value); }

    public string DisplayName
    {
        get
        {
            var name = string.IsNullOrWhiteSpace(FriendlyName) ? Name : FriendlyName;
            return InstanceCount > 1 && IsGroupParent ? $"{name} ({InstanceCount})" : name;
        }
    }

    public string RoleBadge => HasWindow ? "UI" : (IsGroupChild ? "Worker" : "");

    public string MemoryFormatted
    {
        get
        {
            double mb = WorkingSetBytes / (1024.0 * 1024.0);
            return mb >= 1024 ? $"{mb / 1024:F1} GB" : $"{mb:F0} MB";
        }
    }

    public string CpuFormatted => CpuPercent.ToString("F1", CultureInfo.CurrentCulture) + "%";

    private static readonly string[] RateUnits = ["B", "KB", "MB", "GB", "TB", "PB"];

    public string DiskFormatted => FormatRate(DiskBytesPerSecond);
    public string DiskReadFormatted => FormatRate(_diskReadBytesPerSecond);
    public string DiskWriteFormatted => FormatRate(_diskWriteBytesPerSecond);

    /// <summary>Localized read/write breakdown for the Disk cells' hover tooltip.</summary>
    public string DiskRatesDetails => Strings.T("DiskLedRates", DiskReadFormatted, DiskWriteFormatted);

    private static string FormatRate(double bytes)
    {
        if (!(bytes > 0)) return "0 B/s";
        var unit = 0;
        while (bytes >= 1000 && unit < RateUnits.Length - 1)
        {
            bytes /= 1000;
            unit++;
        }
        return string.Create(CultureInfo.CurrentCulture, $"{bytes:0.#} {RateUnits[unit]}/s");
    }

    // The grid column and the copied process info must speak the interface language,
    // so the enum name becomes the "Priority<Key>" catalog lookup. The guard counts the
    // composed prefix as a use of every Priority* key (dynamicKeyPrefixes).
    public string PriorityFormatted => Strings.T($"Priority{Priority}");

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
