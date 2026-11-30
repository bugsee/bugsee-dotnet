using System.Linq;
using BugseePlugin.Internal.Channel;
using Xunit;

namespace BugseePlugin.Tests.Channel;

// NOTE: the numbers asserted here are the fixture values in BreadcrumbLevelTable (from the workbook and the
// sync reports). They are NOT extracted from the SDKs by a build step; a later task replaces them.
public class BreadcrumbLevelTableTests
{
    [Fact]
    public void ManagedNamesAreTheSharedLowercaseWireNames()
    {
        Assert.Equal(new[] { "debug", "info", "warning", "error", "fatal" }, BreadcrumbLevelTable.ManagedNames);
    }

    [Theory]
    [InlineData("Android")]
    [InlineData("Ios")]
    public void EveryManagedNameHasARungOnEveryPlatformAndNothingElse(string pName)
    {
        var p = System.Enum.Parse<ChannelPlatform>(pName);
        var table = BreadcrumbLevelTable.ValuesFor(p);
        Assert.Equal(BreadcrumbLevelTable.ManagedNames.OrderBy(x => x), table.Keys.OrderBy(x => x));
        foreach (var name in BreadcrumbLevelTable.ManagedNames)
        {
            Assert.True(BreadcrumbLevelTable.TryToNative(p, name, out var n));
            Assert.Equal(table[name], n);
        }
    }

    [Fact]
    public void AndroidIsAscendingAndIosDescending()
    {
        var a = BreadcrumbLevelTable.AndroidValues;
        Assert.True(a["debug"] < a["info"] && a["info"] < a["warning"] && a["warning"] < a["error"] && a["error"] < a["fatal"]);
        var i = BreadcrumbLevelTable.IosValues;
        Assert.True(i["debug"] > i["info"] && i["info"] > i["warning"] && i["warning"] > i["error"]);
    }

    [Fact]
    public void TheNumbersAreInvertedSoAnAndroidIntegerMustNeverBePassedToIos()
    {
        foreach (var name in new[] { "debug", "info", "warning", "error" })
        {
            Assert.NotEqual(BreadcrumbLevelTable.AndroidValues[name], BreadcrumbLevelTable.IosValues[name]);
        }
    }

    [Fact]
    public void FatalHasNoIosRungAndIsStoredAsError()
    {
        Assert.Equal(BreadcrumbLevelTable.IosValues["error"], BreadcrumbLevelTable.IosValues["fatal"]);
        Assert.NotEqual(BreadcrumbLevelTable.AndroidValues["error"], BreadcrumbLevelTable.AndroidValues["fatal"]);
    }

    [Fact]
    public void FixtureValues()
    {
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, BreadcrumbLevelTable.ManagedNames.Select(n => BreadcrumbLevelTable.AndroidValues[n]));
        Assert.Equal(new[] { 4, 3, 2, 1, 1 }, BreadcrumbLevelTable.ManagedNames.Select(n => BreadcrumbLevelTable.IosValues[n]));
        Assert.Equal(5, BreadcrumbLevelTable.IosVerbose);
    }

    [Theory]
    [InlineData("verbose")]
    [InlineData("trace")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("4")]
    public void UnknownNamesAreRejectedOnBothPlatforms(string? name)
    {
        Assert.False(BreadcrumbLevelTable.TryToNative(ChannelPlatform.Android, name, out _));
        Assert.False(BreadcrumbLevelTable.TryToNative(ChannelPlatform.Ios, name, out _));
    }

    [Fact]
    public void AndroidReadBackRoundTripsEveryName()
    {
        foreach (var name in BreadcrumbLevelTable.ManagedNames)
        {
            BreadcrumbLevelTable.TryToNative(ChannelPlatform.Android, name, out var n);
            Assert.True(BreadcrumbLevelTable.TryFromNative(ChannelPlatform.Android, n, out var back));
            Assert.Equal(name, back);
        }
        Assert.False(BreadcrumbLevelTable.TryFromNative(ChannelPlatform.Android, 0, out _));
        Assert.False(BreadcrumbLevelTable.TryFromNative(ChannelPlatform.Android, 6, out _));
    }

    [Fact]
    public void IosReadBackFatalComesBackAsErrorAndVerboseAsDebug()
    {
        foreach (var name in new[] { "debug", "info", "warning", "error" })
        {
            BreadcrumbLevelTable.TryToNative(ChannelPlatform.Ios, name, out var n);
            BreadcrumbLevelTable.TryFromNative(ChannelPlatform.Ios, n, out var back);
            Assert.Equal(name, back);
        }
        BreadcrumbLevelTable.TryToNative(ChannelPlatform.Ios, "fatal", out var fatal);
        BreadcrumbLevelTable.TryFromNative(ChannelPlatform.Ios, fatal, out var fatalBack);
        Assert.Equal("error", fatalBack);
        Assert.True(BreadcrumbLevelTable.TryFromNative(ChannelPlatform.Ios, BreadcrumbLevelTable.IosVerbose, out var verbose));
        Assert.Equal("debug", verbose);
        Assert.False(BreadcrumbLevelTable.TryFromNative(ChannelPlatform.Ios, 0, out _));
    }

    [Fact]
    public void NameMatchingIsCultureIndependent()
    {
        var old = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("tr-TR");
            Assert.True(BreadcrumbLevelTable.TryToNative(ChannelPlatform.Android, "INFO", out var n));
            Assert.Equal(2, n);
        }
        finally { System.Globalization.CultureInfo.CurrentCulture = old; }
    }
}
