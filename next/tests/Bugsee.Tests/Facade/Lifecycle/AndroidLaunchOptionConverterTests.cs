using System.Collections.Generic;
using System.Linq;
using BugseePlugin.Internal.Facade.Lifecycle;
using BugseePlugin.Internal.Options;
using Xunit;

namespace BugseePlugin.Tests.Facade.LifecycleArea;

public class AndroidLaunchOptionConverterTests
{
    private static AndroidOptionConversion Convert(params (string Key, object? Value)[] pairs) =>
        AndroidLaunchOptionConverter.Convert(pairs.ToDictionary(p => p.Key, p => p.Value));

    [Fact]
    public void ABooleanStaysABoolean()
    {
        var r = Convert((OptionKeys.CaptureVideo.Key, true));
        var o = Assert.Single(r.Options);
        Assert.Equal(new AndroidNativeOption(OptionKeys.CaptureVideo.Key, AndroidOptionValueKind.Bool, true, null), o);
        Assert.Empty(r.Rejected);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(5L)]
    [InlineData((short)5)]
    public void AnIntegerOfAnyWidthBecomesAnInt(object value)
    {
        var o = Assert.Single(Convert((OptionKeys.Duration.Key, value)).Options);
        Assert.Equal(AndroidOptionValueKind.Int, o.Kind);
        Assert.Equal(5, o.Value);
    }

    [Fact]
    public void ALongOutsideTheIntRangeIsRejectedByNameOnly()
    {
        var r = Convert((OptionKeys.Duration.Key, 5_000_000_000L));
        Assert.Empty(r.Options);
        Assert.Equal(new[] { OptionKeys.Duration.Key }, r.Rejected);
    }

    [Fact]
    public void AFloatOptionAcceptsADoubleAndAnInteger()
    {
        var a = Assert.Single(Convert((OptionKeys.PerformanceSampleRate.Key, 0.25)).Options);
        Assert.Equal(AndroidOptionValueKind.Float, a.Kind);
        Assert.Equal(0.25f, a.Value);
        var b = Assert.Single(Convert((OptionKeys.PerformanceSampleRate.Key, 1)).Options);
        Assert.Equal(1f, b.Value);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ANonFiniteFloatIsRejected(double value)
    {
        var r = Convert((OptionKeys.PerformanceSampleRate.Key, value));
        Assert.Empty(r.Options);
        Assert.Single(r.Rejected);
    }

    [Fact]
    public void AStringOptionStaysAString()
    {
        var o = Assert.Single(Convert((OptionKeys.HiddenEndpoint.Key, "https://example.invalid")).Options);
        Assert.Equal(AndroidOptionValueKind.String, o.Kind);
        Assert.Equal("https://example.invalid", o.Value);
    }

    [Theory]
    [InlineData("capture.video.frame-rate", "FrameRate")]
    [InlineData("capture.video.quality", "VideoQuality")]
    [InlineData("reporting.defaults.crash-priority", "IssueSeverity")]
    [InlineData("reporting.defaults.error-priority", "IssueSeverity")]
    [InlineData("reporting.defaults.bug-priority", "IssueSeverity")]
    [InlineData("capture.logs.level", "LogLevel")]
    public void AnEnumOptionKeepsTheNativeIntegerAndNamesItsEnumClass(string suffix, string kindName)
    {
        var o = Assert.Single(Convert((OptionKeys.Prefix + suffix, 2)).Options);
        Assert.Equal(AndroidOptionValueKind.Enum, o.Kind);
        Assert.Equal(2, o.Value);
        Assert.Equal(System.Enum.Parse<NativeEnumKind>(kindName), o.EnumKind);
    }

    [Fact]
    public void EveryEnumValuedAndroidKeyHasAnEnumClass()
    {
        foreach (var key in OptionKeys.All.Where(k => k.ValueType == OptionValueType.Enum && k.IsAcceptedBy(BugseePlugin.Internal.Safety.NativePlatform.Android)))
        {
            Assert.True(AndroidLaunchOptionConverter.EnumKindOf(key.Key).HasValue, key.Key + " has no enum class");
        }
    }

    [Fact]
    public void ALogLevelOutsideTheByteRangeIsRejected()
    {
        var r = Convert((OptionKeys.CaptureLogsLevel.Key, 1000));
        Assert.Empty(r.Options);
        Assert.Single(r.Rejected);
    }

    [Fact]
    public void AWrongTypeIsRejectedByKeyNameNotValue()
    {
        var r = Convert((OptionKeys.CaptureVideo.Key, "SECRET-VALUE-123"), (OptionKeys.Duration.Key, "x"), (OptionKeys.CaptureLogs.Key, null));
        Assert.Empty(r.Options);
        Assert.Equal(3, r.Rejected.Count);
        Assert.DoesNotContain(r.Rejected, x => x.Contains("SECRET"));
    }

    [Fact]
    public void AnUnknownKeyAndAMapKeyAreRejected()
    {
        var r = Convert(("not.a.key", 1), (OptionKeys.HiddenWrapper.Key, new Dictionary<string, object?>()));
        Assert.Empty(r.Options);
        Assert.Equal(2, r.Rejected.Count);
    }

    [Fact]
    public void ACrashMaskIsAnInt()
    {
        var o = Assert.Single(Convert((OptionKeys.CaptureCrashSignals.Key, 6)).Options);
        Assert.Equal(AndroidOptionValueKind.Int, o.Kind);
        Assert.Equal(6, o.Value);
    }

    [Fact]
    public void GoodAndBadKeysAreSeparated()
    {
        var r = Convert((OptionKeys.CaptureVideo.Key, false), (OptionKeys.Duration.Key, "x"), (OptionKeys.CaptureLogs.Key, true));
        Assert.Equal(2, r.Options.Count);
        Assert.Equal(new[] { OptionKeys.Duration.Key }, r.Rejected);
    }
}
