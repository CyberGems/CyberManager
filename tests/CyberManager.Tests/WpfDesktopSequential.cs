using Xunit;

namespace CyberManager.Tests;

/// <summary>Native WPF windows share focus, mouse capture and the desktop compositor.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class WpfDesktopSequential
{
    public const string Name = "WPF desktop";
}
