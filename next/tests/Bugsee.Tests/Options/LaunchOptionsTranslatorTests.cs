using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Options;
using BugseePlugin.Internal.Safety;
using Xunit;

namespace BugseePlugin.Tests.Options;

/// <summary>Facade plan A7 and the crash-mask assembly: public launch options become native keys, gated per platform.</summary>
public class LaunchOptionsTranslatorTests
{
    private static LaunchPlan Plan(NativePlatform p, BugseeLaunchOptions? o, bool ndk = true, Architecture arch = Architecture.Arm64)
        => LaunchOptionsTranslator.Translate(p, o, ndk, arch);

    private static string K(string suffix) => OptionKeys.Prefix + suffix;

    public static IEnumerable<object[]> SharedRows() => new[]
    {
        new object[] { "FrameRate", BugseeFrameRate.Medium, "capture.video.frame-rate", 2 },
        new object[] { "MaxRecordingTime", 30, "config.duration", 30 },
        new object[] { "ShakeToReport", true, "reporting.triggers.shake", true },
        new object[] { "CrashReport", false, "detect.crash", false },
        new object[] { "VideoEnabled", false, "capture.video", false },
        new object[] { "CaptureLogs", false, "capture.logs", false },
        new object[] { "MonitorNetwork", false, "capture.network", false },
        new object[] { "ReportPrioritySelector", true, "reporting.ui.priority-selector-enabled", true },
        new object[] { "DefaultCrashPriority", BugseeSeverityLevel.High, "reporting.defaults.crash-priority", 3 },
        new object[] { "DefaultBugPriority", BugseeSeverityLevel.Critical, "reporting.defaults.bug-priority", 4 },
        new object[] { "ScreenshotEnabled", false, "capture.screenshot", false },
        new object[] { "ViewHierarchyEnabled", false, "capture.view-hierarchy", false },
        new object[] { "WifiOnlyUpload", true, "config.wifi-only-upload", true },
        new object[] { "MaxDataSize", 100, "config.max-data-size", 100 },
        new object[] { "MaxNetworkBodySize", 40000, "capture.network.body-size-limit", 40000 },
        new object[] { "ReportSummaryRequired", true, "reporting.ui.summary-required", true },
        new object[] { "ReportDescriptionRequired", true, "reporting.ui.description-required", true },
        new object[] { "ReportEmailRequired", true, "reporting.ui.email-required", true },
        new object[] { "DetectExit", true, "detect.exit", true },
        new object[] { "DetectAppExit", true, "detect.exit", true },
        new object[] { "CaptureBreadcrumbs", true, "capture.breadcrumbs", true },
        new object[] { "MaxPendingReports", 5, "config.max-pending-reports", 5 },
        new object[] { "MaxPendingReportAge", 7, "config.max-pending-report-age", 7 },
        new object[] { "DetectHang", true, "detect.hang", true },
        new object[] { "PerformanceEnabled", false, "performance.enabled", false },
        new object[] { "PerformanceSampleRate", 0.5f, "performance.sample-rate", 0.5f },
    };

    [Theory]
    [MemberData(nameof(SharedRows))]
    public void ASharedPropertyBecomesItsNativeKeyOnBothPlatforms(string property, object value, string keySuffix, object expected)
    {
        foreach (var (platform, options) in new (NativePlatform, BugseeLaunchOptions)[]
                 { (NativePlatform.Android, new AndroidLaunchOptions()), (NativePlatform.Ios, new IOSLaunchOptions()) })
        {
            options.GetType().GetProperty(property)!.SetValue(options, value);
            var plan = Plan(platform, options);
            Assert.True(plan.Ok);
            Assert.Equal(expected, plan.Options[K(keySuffix)]);
            Assert.Empty(plan.DroppedForPlatform);
        }
    }

    [Fact]
    public void AndroidOnlyPropertiesBecomeKeysOnAndroid()
    {
        var o = new AndroidLaunchOptions
        {
            NotificationBarTrigger = true,
            LogLevel = BugseeLogLevel.Warning,
            VideoQuality = BugseeAndroidVideoQuality.High,
            ReportingTriggerByBroadcast = true,
            ReportHandlerCallbackTimeout = 12,
            ReportingDefaultErrorPriority = BugseeSeverityLevel.Medium,
        };
        var p = Plan(NativePlatform.Android, o).Options;
        Assert.Equal(true, p[K("reporting.triggers.notification-bar")]);
        Assert.Equal(2, p[K("capture.logs.level")]);
        Assert.Equal(2, p[K("capture.video.quality")]);
        Assert.Equal(true, p[K("reporting.triggers.broadcast")]);
        Assert.Equal(12, p[K("config.report-handler-callback-timeout")]);
        Assert.Equal(2, p[K("reporting.defaults.error-priority")]);
    }

    [Fact]
    public void IosOnlyPropertiesBecomeKeysOnIos()
    {
        var o = new IOSLaunchOptions { MonitorDiskSpace = true, MonitorBluetoothStatus = true, CaptureOSLogs = true, CaptureAVPlayer = true, CaptureDeviceAndNetworkNames = true };
        var p = Plan(NativePlatform.Ios, o).Options;
        Assert.Equal(true, p[K("capture.disk-space")]);
        Assert.Equal(true, p[K("capture.bluetooth-status")]);
        Assert.Equal(true, p[K("capture.logs.oslog")]);
        Assert.Equal(true, p[K("capture.avplayer")]);
        Assert.Equal(true, p[K("capture.device-network-names")]);
    }

    [Fact]
    public void AKeyThePlatformDoesNotAcceptIsDroppedAndReportedByNameOnly()
    {
        var o = new AndroidLaunchOptions { CaptureDeviceAndNetworkNames = true };
        var plan = Plan(NativePlatform.Android, o);
        Assert.DoesNotContain(K("capture.device-network-names"), plan.Options.Keys);
        Assert.Equal(new[] { K("capture.device-network-names") }, plan.DroppedForPlatform);

        var ios = new IOSLaunchOptions();
        ios.SetCustomOption(K("reporting.triggers.notification-bar"), true);
        var iosPlan = Plan(NativePlatform.Ios, ios);
        Assert.Equal(new[] { K("reporting.triggers.notification-bar") }, iosPlan.DroppedForPlatform);
        Assert.DoesNotContain(K("reporting.triggers.notification-bar"), iosPlan.Options.Keys);
    }

    [Fact]
    public void NothingSetSendsNothingButTheCrashMask()
    {
        Assert.Equal(new[] { K("capture.crash-signals") }, Plan(NativePlatform.Android, new AndroidLaunchOptions()).Options.Keys.ToArray());
        Assert.Empty(Plan(NativePlatform.Ios, new IOSLaunchOptions()).Options);
        Assert.Empty(Plan(NativePlatform.Ios, null).Options);
    }

    [Fact]
    public void ObsoleteStoredOnlyPropertiesAreReportedAndNotSent()
    {
#pragma warning disable CS0618
        var o = new AndroidLaunchOptions { VideoMode = BugseeAndroidVideoMode.V1, ServiceMode = true };
#pragma warning restore CS0618
        var plan = Plan(NativePlatform.Android, o);
        Assert.Equal(new[] { "ServiceMode", "VideoMode" }, plan.StoredOnly.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.DoesNotContain(plan.Options.Keys, k => k.Contains("video.mode"));
    }

    [Fact]
    public void CustomOptionsPassTheGateAndUnknownKeysAreReportedNotForwarded()
    {
        var o = new AndroidLaunchOptions();
        o.SetCustomOption(K("reporting.triggers.screenshot"), false);
        o.SetCustomOption("not.a.known.key", 1);
        var plan = Plan(NativePlatform.Android, o);
        Assert.Equal(false, plan.Options[K("reporting.triggers.screenshot")]);
        Assert.Equal(new[] { "not.a.known.key" }, plan.Unknown);
        Assert.DoesNotContain("not.a.known.key", plan.Options.Keys);
    }

    [Fact]
    public void ACustomOptionDoesNotOverrideAPropertyTheEmbedderSetOnTheObject()
    {
        var o = new IOSLaunchOptions { MaxRecordingTime = 20 };
        o.SetCustomOption(K("config.duration"), 99);
        Assert.Equal(20, Plan(NativePlatform.Ios, o).Options[K("config.duration")]);
    }

    [Fact]
    public void TranslatingDoesNotChangeTheOptionsObject()
    {
        var o = new IOSLaunchOptions { MaxRecordingTime = 20 };
        var before = o.SerializeOptions().ToDictionary(p => p.Key, p => p.Value);
        Plan(NativePlatform.Ios, o);
        Plan(NativePlatform.Android, o);
        Assert.Equal(before, o.SerializeOptions().ToDictionary(p => p.Key, p => p.Value));
    }

    // ---- endpoint ----

    [Fact]
    public void AValidEndpointIsNormalizedAndWrittenToTheHiddenKeyOnBothPlatforms()
    {
        foreach (var (platform, options) in new (NativePlatform, BugseeLaunchOptions)[]
                 { (NativePlatform.Android, new AndroidLaunchOptions { Endpoint = "https://ingest.example.test/base/" }),
                   (NativePlatform.Ios, new IOSLaunchOptions { Endpoint = "https://ingest.example.test/base/" }) })
        {
            var plan = Plan(platform, options);
            Assert.True(plan.Ok);
            Assert.Equal("https://ingest.example.test/base", plan.Options[OptionKeys.HiddenEndpoint.Key]);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ftp://x.example.test")]
    [InlineData("https://x.example.test/v2")]
    [InlineData("https://user:SECRETPASS@x.example.test")]
    public void AnInvalidEndpointFailsThePlanInsteadOfFallingBackToTheCloud(string endpoint)
    {
        var plan = Plan(NativePlatform.Ios, new IOSLaunchOptions { Endpoint = endpoint });
        Assert.False(plan.Ok);
        Assert.Equal(LaunchPlanFailure.InvalidEndpoint, plan.Failure);
        Assert.DoesNotContain(OptionKeys.HiddenEndpoint.Key, plan.Options.Keys);
    }

    // ---- crash signals ----

    [Fact]
    public void TheEmbedderMaskIsPassedUnchangedOnBothPlatforms()
    {
        var mask = BugseeCrashSignals.Abrt | BugseeCrashSignals.Segv;
        var android = Plan(NativePlatform.Android, new AndroidLaunchOptions { CrashSignals = mask });
        Assert.Equal((int)mask, android.Options[OptionKeys.CaptureCrashSignals.Key]);
        Assert.Equal((CrashSignals)(int)mask, android.CrashSignals);
        var ios = Plan(NativePlatform.Ios, new IOSLaunchOptions { CrashSignals = mask });
        Assert.Equal((CrashSignals)(int)mask, ios.CrashSignals);
    }

    [Theory]
    [InlineData(Architecture.Arm64, 1 | 8 | 32 | 16)]
    [InlineData(Architecture.X64, 1 | 8 | 32)]
    [InlineData(Architecture.X86, 1 | 8 | 32)]
    public void WithoutAMaskTheInterimDotNetDefaultApplies(Architecture arch, int expectedBits)
    {
        // ABRT=1 ILL=8 TRAP=32 FPE=16 (the native bit values); an internal enum cannot be a public test parameter
        var expected = (CrashSignals)expectedBits;
        var android = Plan(NativePlatform.Android, new AndroidLaunchOptions(), true, arch);
        Assert.Equal(expected, android.CrashSignals);
        Assert.Equal((int)expected, android.Options[OptionKeys.CaptureCrashSignals.Key]);
        var ios = Plan(NativePlatform.Ios, new IOSLaunchOptions(), true, arch);
        Assert.Equal(expected, ios.CrashSignals);
    }

    [Fact]
    public void TheDefaultNeverIncludesSegvOrBusSoARuntimeNullReferenceIsNotACrash()
    {
        var plan = Plan(NativePlatform.Android, null);
        Assert.Equal(0, (int)plan.CrashSignals! & (int)(CrashSignals.Segv | CrashSignals.Bus));
    }

    [Fact]
    public void OnIosTheMaskTravelsOnlyInTheSeparateFieldNeverAsAnOptionKey()
    {
        var plan = Plan(NativePlatform.Ios, new IOSLaunchOptions { CrashSignals = BugseeCrashSignals.Abrt });
        Assert.DoesNotContain(OptionKeys.CaptureCrashSignals.Key, plan.Options.Keys);
        Assert.Equal(CrashSignals.Abrt, plan.CrashSignals);
    }

    [Fact]
    public void ARawCrashSignalsKeyFromTheEmbedderFeedsTheMaskAndIsNeverSentTwiceOnIos()
    {
        var ios = new IOSLaunchOptions();
        ios.SetCustomOption(OptionKeys.CaptureCrashSignals.Key, 1);
        var iosPlan = Plan(NativePlatform.Ios, ios);
        Assert.Equal(CrashSignals.Abrt, iosPlan.CrashSignals);
        Assert.DoesNotContain(OptionKeys.CaptureCrashSignals.Key, iosPlan.Options.Keys);

        var android = new AndroidLaunchOptions();
        android.SetCustomOption(OptionKeys.CaptureCrashSignals.Key, 1);
        var androidPlan = Plan(NativePlatform.Android, android);
        Assert.Equal(1, androidPlan.Options[OptionKeys.CaptureCrashSignals.Key]);
        Assert.Equal(CrashSignals.Abrt, androidPlan.CrashSignals);
    }

    [Fact]
    public void WithoutTheNdkModuleTheAndroidKeyIsDroppedAndReportedButTheMaskStaysInThePlan()
    {
        var plan = Plan(NativePlatform.Android, new AndroidLaunchOptions { CrashSignals = BugseeCrashSignals.Abrt }, ndk: false);
        Assert.DoesNotContain(OptionKeys.CaptureCrashSignals.Key, plan.Options.Keys);
        Assert.Contains(OptionKeys.CaptureCrashSignals.Key, plan.DroppedForPlatform);
        Assert.Equal(CrashSignals.Abrt, plan.CrashSignals);
    }

    [Fact]
    public void TheSdkDefaultSentinelIsAcceptedAloneAndRejectedCombined()
    {
        var ok = Plan(NativePlatform.Ios, new IOSLaunchOptions { CrashSignals = BugseeCrashSignals.SdkDefault });
        Assert.True(ok.Ok);
        Assert.Equal(CrashSignals.Default, ok.CrashSignals);
        var bad = Plan(NativePlatform.Ios, new IOSLaunchOptions { CrashSignals = BugseeCrashSignals.SdkDefault | BugseeCrashSignals.Abrt });
        Assert.Equal(LaunchPlanFailure.InvalidCrashSignals, bad.Failure);
        var unknownBits = Plan(NativePlatform.Ios, new IOSLaunchOptions { CrashSignals = (BugseeCrashSignals)1024 });
        Assert.Equal(LaunchPlanFailure.InvalidCrashSignals, unknownBits.Failure);
    }

    [Fact]
    public void ThePublicMaskEnumHasTheNativeBitValues()
    {
        foreach (var name in Enum.GetNames(typeof(CrashSignals)))
        {
            Assert.Equal((int)Enum.Parse<CrashSignals>(name), (int)Enum.Parse<BugseeCrashSignals>(name == "Default" ? "SdkDefault" : name));
        }
    }

    // ---- reserved crash handler strategy ----

    [Theory]
    [InlineData(BugseeCrashHandlerStrategy.ChainAtStart)]
    [InlineData(BugseeCrashHandlerStrategy.Preload)]
    [InlineData(BugseeCrashHandlerStrategy.Auto)]
    public void TheCrashHandlerStrategyIsInertOnBothPlatforms(BugseeCrashHandlerStrategy strategy)
    {
        foreach (var platform in new[] { NativePlatform.Android, NativePlatform.Ios })
        {
            BugseeLaunchOptions Make(bool set)
            {
                BugseeLaunchOptions o = platform == NativePlatform.Android ? new AndroidLaunchOptions() : new IOSLaunchOptions();
                o.MaxRecordingTime = 11;
                if (set) o.CrashHandlerStrategy = strategy;
                return o;
            }
            var baseline = Plan(platform, Make(false));
            var withStrategy = Plan(platform, Make(true));
            Assert.Equal(baseline.Options.OrderBy(p => p.Key).Select(p => p.Key + "=" + p.Value), withStrategy.Options.OrderBy(p => p.Key).Select(p => p.Key + "=" + p.Value));
            Assert.Equal(baseline.CrashSignals, withStrategy.CrashSignals);
            Assert.Equal(baseline.DroppedForPlatform, withStrategy.DroppedForPlatform);
            Assert.Equal(baseline.Unknown, withStrategy.Unknown);
        }
    }

    [Fact]
    public void TheStrategyEnumHasExactlyTheFourReservedNames()
    {
        Assert.Equal(new[] { "Default", "ChainAtStart", "Preload", "Auto" }, Enum.GetNames(typeof(BugseeCrashHandlerStrategy)));
    }

    // ---- hold control ----

    [Fact]
    public void TheHoldReleaseChoiceTravelsInThePlanAndIsNotAnOptionKey()
    {
        var plan = Plan(NativePlatform.Android, new AndroidLaunchOptions { StartupHoldRelease = BugseeStartupHoldRelease.Early });
        Assert.Equal(BugseeStartupHoldRelease.Early, plan.HoldRelease);
        Assert.DoesNotContain(plan.Options.Keys, k => k.Contains("hold"));
        Assert.Equal(BugseeStartupHoldRelease.AfterFirstPublish, Plan(NativePlatform.Android, null).HoldRelease);
        Assert.Equal(BugseeStartupHoldRelease.AfterFirstPublish, Plan(NativePlatform.Ios, new IOSLaunchOptions()).HoldRelease);
    }
}
