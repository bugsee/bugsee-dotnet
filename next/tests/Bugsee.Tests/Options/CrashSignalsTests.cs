using System;
using System.Linq;
using BugseePlugin.Internal.Options;
using BugseePlugin.Internal.Safety;
using BugseePlugin.Tests.Reports;
using Xunit;

namespace BugseePlugin.Tests.Options;

/// <summary>Crash-signal bit values verified against both pinned SDKs (iOS BugseeCrashSignals, Android NDK CrashSignals).</summary>
public class CrashSignalsTests
{
    private static long Value(NativePlatform platform, string enumName, string member) =>
        NativeEnumFixture.Load().Single(r => r.Platform == platform && r.EnumName == enumName && r.Member == member).Value;

    [Fact]
    public void BitValuesMatchTheIosHeader()
    {
        const string e = "BugseeCrashSignals";
        Assert.Equal((long)CrashSignals.None, Value(NativePlatform.Ios, e, "None"));
        Assert.Equal((long)CrashSignals.Abrt, Value(NativePlatform.Ios, e, "ABRT"));
        Assert.Equal((long)CrashSignals.Segv, Value(NativePlatform.Ios, e, "SEGV"));
        Assert.Equal((long)CrashSignals.Bus, Value(NativePlatform.Ios, e, "BUS"));
        Assert.Equal((long)CrashSignals.Ill, Value(NativePlatform.Ios, e, "ILL"));
        Assert.Equal((long)CrashSignals.Fpe, Value(NativePlatform.Ios, e, "FPE"));
        Assert.Equal((long)CrashSignals.Trap, Value(NativePlatform.Ios, e, "TRAP"));
        Assert.Equal((long)CrashSignals.All, Value(NativePlatform.Ios, e, "All"));
        Assert.Equal((long)CrashSignals.Default, Value(NativePlatform.Ios, e, "Default"));
    }

    [Fact]
    public void BitValuesMatchTheAndroidNdkConstants()
    {
        const string e = "CrashSignals";
        Assert.Equal((long)CrashSignals.None, Value(NativePlatform.Android, e, "NONE"));
        Assert.Equal((long)CrashSignals.Abrt, Value(NativePlatform.Android, e, "ABRT"));
        Assert.Equal((long)CrashSignals.Segv, Value(NativePlatform.Android, e, "SEGV"));
        Assert.Equal((long)CrashSignals.Bus, Value(NativePlatform.Android, e, "BUS"));
        Assert.Equal((long)CrashSignals.Ill, Value(NativePlatform.Android, e, "ILL"));
        Assert.Equal((long)CrashSignals.Fpe, Value(NativePlatform.Android, e, "FPE"));
        Assert.Equal((long)CrashSignals.Trap, Value(NativePlatform.Android, e, "TRAP"));
        Assert.Equal((long)CrashSignals.All, Value(NativePlatform.Android, e, "ALL"));
        Assert.Equal((long)CrashSignals.Default, Value(NativePlatform.Android, e, "DEFAULT"));
    }

    [Fact]
    public void TheTwoSdksAgreeOnEveryBit()
    {
        var ios = NativeEnumFixture.For("BugseeCrashSignals").ToDictionary(r => r.Member.ToUpperInvariant(), r => r.Value);
        var android = NativeEnumFixture.For("CrashSignals").ToDictionary(r => r.Member.ToUpperInvariant(), r => r.Value);
        Assert.Equal(ios, android);
    }

    [Fact]
    public void ExactBitLayoutFromTheTask()
    {
        Assert.Equal(1, (int)CrashSignals.Abrt);
        Assert.Equal(2, (int)CrashSignals.Segv);
        Assert.Equal(4, (int)CrashSignals.Bus);
        Assert.Equal(8, (int)CrashSignals.Ill);
        Assert.Equal(16, (int)CrashSignals.Fpe);
        Assert.Equal(32, (int)CrashSignals.Trap);
        Assert.Equal(128, (int)CrashSignals.Default);
    }

    [Fact]
    public void CrashHandlerTypeMatchesTheIosHeader()
    {
        const string e = "BugseeCrashHandlerType";
        Assert.Equal((long)CrashHandlerType.Bsd, Value(NativePlatform.Ios, e, "BSD"));
        Assert.Equal((long)CrashHandlerType.Mach, Value(NativePlatform.Ios, e, "Mach"));
        Assert.Equal((long)CrashHandlerType.MachAndBsd, Value(NativePlatform.Ios, e, "MachAndBSD"));
    }

    [Fact]
    public void ManagedEnumsHaveExactlyTheNativeMembers()
    {
        Assert.Equal(
            NativeEnumFixture.For("BugseeCrashSignals").Count,
            Enum.GetNames<CrashSignals>().Length);
        Assert.Equal(NativeEnumFixture.For("BugseeCrashHandlerType").Count, Enum.GetNames<CrashHandlerType>().Length);
    }

    [Fact]
    public void ToOptionValueAcceptsCombinationsAndTheSentinelAlone()
    {
        Assert.Equal(1 | 8 | 32, CrashSignalMask.ToOptionValue(CrashSignals.Abrt | CrashSignals.Ill | CrashSignals.Trap));
        Assert.Equal(63, CrashSignalMask.ToOptionValue(CrashSignals.All));
        Assert.Equal(0, CrashSignalMask.ToOptionValue(CrashSignals.None));
        Assert.Equal(128, CrashSignalMask.ToOptionValue(CrashSignals.Default));
    }

    [Fact]
    public void ToOptionValueRefusesUnknownBitsAndSentinelMixedWithSignals()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CrashSignalMask.ToOptionValue((CrashSignals)64));
        Assert.Throws<ArgumentOutOfRangeException>(() => CrashSignalMask.ToOptionValue((CrashSignals)256));
        Assert.Throws<ArgumentOutOfRangeException>(() => CrashSignalMask.ToOptionValue(CrashSignals.Default | CrashSignals.Abrt));
    }

    [Fact]
    public void TheOnlyChosenDefaultIsTheDotNetProposalAndTheSdkSentinelIsNotOne()
    {
        // The proposal lives in one place, CrashSignalMask.DefaultForDotNet (see CrashSignalDefaultTests). Nothing else
        // returns a "recommended" mask, and the option registry has no default for the key.
        var members = typeof(CrashSignalMask).GetMembers(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly)
            .Where(m => m is System.Reflection.MethodInfo)
            .Select(m => m.Name).Distinct().OrderBy(n => n).ToArray();
        Assert.Equal(new[] { "DefaultForDotNet", "ToOptionValue" }, members);
        Assert.DoesNotContain(typeof(OptionKey).GetProperties(), p => p.Name.Contains("Default"));
    }
}
