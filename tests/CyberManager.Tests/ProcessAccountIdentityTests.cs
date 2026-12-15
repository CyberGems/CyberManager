using System.Security.Principal;
using CyberManager.Common.Models;
using Xunit;

namespace CyberManager.Tests;

public class ProcessAccountIdentityTests
{
    [Theory]
    [InlineData("SYSTEM", true)]
    [InlineData(@"NT AUTHORITY\SYSTEM", true)]
    [InlineData(@"nt authority\system", true)]
    [InlineData(@"CORP\SYSTEM", false)]
    [InlineData(@"CARLOS-PC\SYSTEM", false)]
    [InlineData(@"NT AUTHORITY\LOCAL SERVICE", false)]
    [InlineData("CARLOS", false)]
    [InlineData("", false)]
    public void OnlyTheSystemAccountReceivesTheSystemGlyph(string account, bool expected) =>
        Assert.Equal(expected, new ProcessInfo { UserName = account }.IsSystemAccount);

    [Fact]
    public void LocalizedSystemAccountAndIdentityChangesAreRecognized()
    {
        var account = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null).Translate(typeof(NTAccount)).Value;
        var process = new ProcessInfo { UserName = @"CORP\Alice" };
        var changed = new List<string?>();
        process.PropertyChanged += (_, args) => changed.Add(args.PropertyName);
        process.UserName = account;
        Assert.True(process.IsSystemAccount);
        Assert.Contains(nameof(ProcessInfo.IsSystemAccount), changed);
        process.UserName = @"CORP\SYSTEM";
        Assert.False(process.IsSystemAccount);
    }
}
