using System;
using BugseePlugin.Internal.Reports;
using BugseePlugin.Internal.Safety;
using Xunit;

namespace BugseePlugin.Tests.Reports;

public class SeverityRulesTests
{
    [Theory]
    [InlineData(NativePlatform.Ios)]
    [InlineData(NativePlatform.Android)]
    public void NativeZeroIsNullNeverALevel(object platform)
    {
        Assert.Null(SeverityRules.FromNative((NativePlatform)platform, 0));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(6)]
    [InlineData(int.MaxValue)]
    public void OutOfRangeNativeValueIsUnsetToo(int value)
    {
        Assert.Null(SeverityRules.FromNative(NativePlatform.Ios, value));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void ValuesOneToFiveCrossByValue(int value)
    {
        Assert.Equal(value, SeverityRules.FromNative(NativePlatform.Ios, value));
        Assert.Equal(value, SeverityRules.ToNative(NativePlatform.Android, value));
        Assert.Equal(value, SeverityRules.ToNative(NativePlatform.Ios, value));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(-3)]
    public void SetterFailsVisiblyOutsideOneToFiveAndDoesNotEchoTheValue(int value)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => SeverityRules.ToNative(NativePlatform.Ios, value));
        Assert.DoesNotContain(value.ToString(), ex.Message.Replace("1 and 5", ""));
    }

    [Fact]
    public void NativeMemberNameUsesThePlatformsOwnName()
    {
        Assert.Equal("VeryLow", SeverityRules.NativeMemberName(NativePlatform.Android, 1));
        Assert.Equal("Low", SeverityRules.NativeMemberName(NativePlatform.Ios, 1));
        Assert.Equal("Blocker", SeverityRules.NativeMemberName(NativePlatform.Ios, 5));
    }
}
