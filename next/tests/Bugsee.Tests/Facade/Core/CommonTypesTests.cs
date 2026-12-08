using System;
using System.Linq;
using BugseePlugin.Internal.Reports;
using BugseePlugin.Internal.Safety;
using Xunit;

namespace BugseePlugin.Tests.Facade.Core;

/// <summary>Shared public types (Public/Common). Values cross by value (design rule 7), so they are pinned here.</summary>
public class CommonTypesTests
{
    [Fact]
    public void SeverityLevelValuesAreTheNativeValues()
    {
        // iOS member names, Android values: they agree by value (NativeEnumTable), Android's name at 1 is VeryLow.
        foreach (var e in NativeEnumTable.Entries.Where(x => x.Platform == NativePlatform.Ios && x.EnumName == NativeEnumTable.IosSeverityEnum))
        {
            var parsed = (BugseeSeverityLevel)Enum.Parse(typeof(BugseeSeverityLevel), e.Member);
            Assert.Equal(e.Value, (long)parsed);
        }
        Assert.Equal(5, Enum.GetValues(typeof(BugseeSeverityLevel)).Length);
        Assert.Equal(SeverityRules.Min, (int)Enum.GetValues(typeof(BugseeSeverityLevel)).Cast<BugseeSeverityLevel>().Min());
        Assert.Equal(SeverityRules.Max, (int)Enum.GetValues(typeof(BugseeSeverityLevel)).Cast<BugseeSeverityLevel>().Max());
    }

    [Fact]
    public void LogLevelKeepsTheOldValuesAndNames()
    {
        Assert.Equal(
            new[] { "Invalid=0", "Error=1", "Warning=2", "Info=3", "Debug=4", "Verbose=5" },
            Enumerate(typeof(BugseeLogLevel)));
    }

    [Fact]
    public void IssueTypeKeepsTheOldValuesAndNames()
    {
        Assert.Equal(new[] { "Bug=1", "Error=2", "Crash=3" }, Enumerate(typeof(BugseeIssueType)));
    }

    private static string[] Enumerate(Type t) =>
        Enum.GetNames(t).Select(n => n + "=" + Convert.ToInt64(Enum.Parse(t, n))).ToArray();

    [Fact]
    public void ColorRoundTripsThroughArgb()
    {
        var c = BugseeColor.FromArgb(0x80, 0x11, 0x22, 0x33);
        Assert.Equal((byte)0x80, c.A);
        Assert.Equal((byte)0x11, c.R);
        Assert.Equal((byte)0x22, c.G);
        Assert.Equal((byte)0x33, c.B);
        Assert.Equal(unchecked((int)0x80112233), c.ToArgb());
        Assert.Equal(c, BugseeColor.FromArgb(c.ToArgb()));
    }

    [Fact]
    public void ColorNegativeArgbKeepsTheAlphaByte()
    {
        var c = BugseeColor.FromArgb(unchecked((int)0xFFFF0000));
        Assert.Equal((byte)0xFF, c.A);
        Assert.Equal((byte)0xFF, c.R);
        Assert.Equal((byte)0, c.G);
        Assert.Equal((byte)0, c.B);
    }

    [Fact]
    public void ColorHexForms()
    {
        var c = BugseeColor.FromArgb(0x80, 0x11, 0xAB, 0x33);
        Assert.Equal("#8011AB33", c.ToHex());
        Assert.Equal("#11AB33", c.ToHtmlHex());
    }

    [Fact]
    public void EmptyColorIsTheDefaultAndOnlyThat()
    {
        Assert.True(BugseeColor.Empty.IsEmpty);
        Assert.True(default(BugseeColor).IsEmpty);
        Assert.Equal(BugseeColor.Empty, default(BugseeColor));
        Assert.False(BugseeColor.FromArgb(0, 0, 0, 1).IsEmpty);
    }
}
