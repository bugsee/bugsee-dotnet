using System.Linq;
using BugseePlugin.Internal.Reports;
using BugseePlugin.Internal.Safety;
using Xunit;

namespace BugseePlugin.Tests.Reports;

/// <summary>
/// 8.5.2/8.5.3: the managed table is a transcription; these tests make drift from the extracted fixture fail in both
/// directions on both platforms.
/// </summary>
public class NativeEnumTableTests
{
    private static readonly string[] SeverityEnums = { NativeEnumTable.AndroidSeverityEnum, NativeEnumTable.IosSeverityEnum };

    [Fact]
    public void FixtureIsPresentAndHasBothPlatforms()
    {
        var rows = NativeEnumFixture.Load();
        Assert.Contains(rows, r => r.Platform == NativePlatform.Android && r.EnumName == "IssueSeverity");
        Assert.Contains(rows, r => r.Platform == NativePlatform.Ios && r.EnumName == "BugseeSeverityLevel");
    }

    [Fact]
    public void TableEqualsTheExtractedSeverityRowsExactly()
    {
        var expected = NativeEnumFixture.Load()
            .Where(r => SeverityEnums.Contains(r.EnumName))
            .Select(r => new NativeEnumEntry(r.Platform, r.EnumName, r.Member, r.Value))
            .OrderBy(e => e.Platform).ThenBy(e => e.Value).ToList();
        var actual = NativeEnumTable.Entries.OrderBy(e => e.Platform).ThenBy(e => e.Value).ToList();
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void IssueSeverityDiffersByNameAtOneAndAgreesByValueEverywhere()
    {
        Assert.Equal("VeryLow", NativeEnumTable.MemberName(NativePlatform.Android, NativeEnumTable.AndroidSeverityEnum, 1));
        Assert.Equal("Low", NativeEnumTable.MemberName(NativePlatform.Ios, NativeEnumTable.IosSeverityEnum, 1));
        Assert.Equal(
            NativeEnumTable.Values(NativePlatform.Android, NativeEnumTable.AndroidSeverityEnum),
            NativeEnumTable.Values(NativePlatform.Ios, NativeEnumTable.IosSeverityEnum));
        Assert.Equal(new long[] { 1, 2, 3, 4, 5 }, NativeEnumTable.Values(NativePlatform.Android, NativeEnumTable.AndroidSeverityEnum));
    }

    [Fact]
    public void CriticalIsStillPresentOnAndroid()
    {
        // The migration doc claims it was removed in 7.x; the pinned source (tag v7.7.0) still has Critical(4).
        Assert.Equal(4, NativeEnumTable.Lookup(NativePlatform.Android, NativeEnumTable.AndroidSeverityEnum, "Critical"));
    }

    [Fact]
    public void LookupOfUnknownMemberIsNullNotAnOrdinal()
    {
        Assert.Null(NativeEnumTable.Lookup(NativePlatform.Ios, NativeEnumTable.IosSeverityEnum, "VeryLow"));
        Assert.Null(NativeEnumTable.Lookup(NativePlatform.Android, NativeEnumTable.AndroidSeverityEnum, "Low"));
    }
}
