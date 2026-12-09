using System.Diagnostics;
using System.Reflection;
using CyberManager.Common.I18n;
using CyberManager.Common.Models;
using CyberManager.Core.Engine;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// The engine returns stable error codes instead of shipping its English diagnostics
/// to the user: every constant in EngineErrorCodes must be a catalog key in all six
/// languages, and the composed priority and status lookups must resolve for every
/// value the process grid can display.
/// </summary>
public class EngineErrorCodesTests
{
    [Fact]
    public void EveryErrorCode_IsACatalogKeyInEveryLanguage()
    {
        var codes = typeof(EngineErrorCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral)
            .Select(field => field.GetRawConstantValue() as string)
            .Where(code => !string.IsNullOrEmpty(code))
            .ToList();

        Assert.NotEmpty(codes);
        foreach (var code in codes)
        {
            foreach (var language in Languages.All)
            {
                Assert.NotNull(Strings.Get(code!, language));
            }
        }
    }

    [Fact]
    public void PriorityFormatted_ResolvesEveryPriorityValue()
    {
        using var _ = Strings.UseLanguage(Lang.English);

        foreach (ProcessPriorityClass priority in Enum.GetValues<ProcessPriorityClass>())
        {
            // A missing key falls back to the key itself; the grid must never show one.
            Assert.NotEqual($"Priority{priority}", new ProcessInfo { Priority = priority }.PriorityFormatted);
        }

        Assert.Equal("Normal", new ProcessInfo { Priority = ProcessPriorityClass.Normal }.PriorityFormatted);
        Assert.Equal("Real Time", new ProcessInfo { Priority = ProcessPriorityClass.RealTime }.PriorityFormatted);
    }

    [Fact]
    public void StatusFormatted_KeysExistForEveryStatusTheGridUses()
    {
        foreach (var status in new[] { "Running", "Suspended", "Exited" })
        {
            foreach (var language in Languages.All)
            {
                Assert.NotNull(Strings.Get(status, language));
            }
        }
    }
}