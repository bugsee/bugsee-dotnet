using System.Collections.Generic;
using BugseePlugin.Internal.Options;
using BugseePlugin.Internal.Safety;
using Xunit;

namespace BugseePlugin.Tests.Options;

public class OptionKeyGateTests
{
    private static Dictionary<string, object?> Sample() => new()
    {
        [OptionKeys.Duration.Key] = 30,
        [OptionKeys.ReportingTriggerBroadcast.Key] = true,        // Android only
        [OptionKeys.ReportHandlerCallbackTimeout.Key] = 10,       // Android only
        [OptionKeys.CaptureCrashHandlerType.Key] = 3,             // iOS only
        [OptionKeys.CaptureAvPlayer.Key] = true,                  // iOS only
        ["com.bugsee.option.made.up"] = "x",
    };

    [Fact]
    public void AndroidOnlyKeysAreNeverForwardedToIos()
    {
        var gated = OptionKeyGate.Gate(NativePlatform.Ios, Sample());
        Assert.True(gated.Accepted.ContainsKey(OptionKeys.Duration.Key));
        Assert.True(gated.Accepted.ContainsKey(OptionKeys.CaptureCrashHandlerType.Key));
        Assert.False(gated.Accepted.ContainsKey(OptionKeys.ReportingTriggerBroadcast.Key));
        Assert.False(gated.Accepted.ContainsKey(OptionKeys.ReportHandlerCallbackTimeout.Key));
        Assert.Contains(OptionKeys.ReportingTriggerBroadcast.Key, gated.DroppedForPlatform);
    }

    [Fact]
    public void IosOnlyKeysAreNotForwardedToAndroid()
    {
        var gated = OptionKeyGate.Gate(NativePlatform.Android, Sample());
        Assert.True(gated.Accepted.ContainsKey(OptionKeys.ReportingTriggerBroadcast.Key));
        Assert.False(gated.Accepted.ContainsKey(OptionKeys.CaptureCrashHandlerType.Key));
        Assert.False(gated.Accepted.ContainsKey(OptionKeys.CaptureAvPlayer.Key));
    }

    [Fact]
    public void NdkOnlyKeysAreDroppedOnAndroidWithoutTheNdkModule()
    {
        var input = new Dictionary<string, object?>
        {
            [OptionKeys.DetectCrashNdk.Key] = true,
            [OptionKeys.CaptureCrashSignals.Key] = 1,
            [OptionKeys.Duration.Key] = 30,
        };
        var without = OptionKeyGate.Gate(NativePlatform.Android, input);
        Assert.Equal(new[] { OptionKeys.DetectCrashNdk.Key, OptionKeys.CaptureCrashSignals.Key }, without.DroppedForPlatform);
        Assert.True(without.Accepted.ContainsKey(OptionKeys.Duration.Key));
        var with = OptionKeyGate.Gate(NativePlatform.Android, input, androidNdkPresent: true);
        Assert.Empty(with.DroppedForPlatform);
        Assert.Equal(3, with.Accepted.Count);
        // iOS accepts the crash-signals key regardless of the Android module.
        Assert.True(OptionKeyGate.Gate(NativePlatform.Ios, input).Accepted.ContainsKey(OptionKeys.CaptureCrashSignals.Key));
    }

    [Fact]
    public void UnknownKeysAreNotForwardedAndAreReportedByNameOnly()
    {
        var gated = OptionKeyGate.Gate(NativePlatform.Ios, Sample());
        Assert.Equal(new[] { "com.bugsee.option.made.up" }, gated.Unknown);
        Assert.DoesNotContain("com.bugsee.option.made.up", gated.Accepted.Keys);
    }

    [Fact]
    public void ValuesPassThroughUntouchedAndInputIsNotMutated()
    {
        var input = Sample();
        var gated = OptionKeyGate.Gate(NativePlatform.Android, input);
        Assert.Equal(30, gated.Accepted[OptionKeys.Duration.Key]);
        Assert.Equal(6, input.Count);
    }

    [Fact]
    public void EveryRegistryKeyIsForwardedExactlyToThePlatformsThatAcceptIt()
    {
        foreach (var platform in new[] { NativePlatform.Android, NativePlatform.Ios })
        {
            var all = new Dictionary<string, object?>();
            foreach (var k in OptionKeys.All) all[k.Key] = 1;
            var gated = OptionKeyGate.Gate(platform, all, androidNdkPresent: true);
            foreach (var k in OptionKeys.All)
            {
                Assert.Equal(k.IsAcceptedBy(platform), gated.Accepted.ContainsKey(k.Key));
            }
        }
    }

    [Fact]
    public void HiddenKeysAreRemovedFromAnyCopyTheWrapperReports()
    {
        var input = new Dictionary<string, object?>
        {
            [OptionKeys.Duration.Key] = 30,
            [OptionKeys.HiddenEndpoint.Key] = "https://example.invalid",
            [OptionKeys.HiddenWrapper.Key] = new Dictionary<string, object?>(),
            [OptionKeys.HiddenDebug.Key] = true,
            [OptionKeys.WrapperInfo.Key] = new Dictionary<string, object?>(),
        };
        var visible = OptionKeyGate.WithoutHidden(input);
        Assert.Equal(new[] { OptionKeys.Duration.Key }, visible.Keys);
    }

    [Fact]
    public void HiddenKeysAreStillForwardedToTheSdkByTheGate()
    {
        var gated = OptionKeyGate.Gate(NativePlatform.Ios, new Dictionary<string, object?>
        {
            [OptionKeys.HiddenEndpoint.Key] = "https://example.invalid",
            [OptionKeys.WrapperInfo.Key] = new Dictionary<string, object?>(),
            [OptionKeys.HiddenWrapper.Key] = new Dictionary<string, object?>(), // Android only
        });
        Assert.True(gated.Accepted.ContainsKey(OptionKeys.HiddenEndpoint.Key));
        Assert.True(gated.Accepted.ContainsKey(OptionKeys.WrapperInfo.Key));
        Assert.False(gated.Accepted.ContainsKey(OptionKeys.HiddenWrapper.Key));
    }
}
