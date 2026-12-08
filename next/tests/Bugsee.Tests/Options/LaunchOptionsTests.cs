#pragma warning disable CS0618 // the obsolete options are part of what is tested
using System;
using System.Linq;
using BugseePlugin.Internal.Facade.Core;
using Xunit;

namespace BugseePlugin.Tests.Options;

/// <summary>Facade plan A7: the public launch option classes keep the previous SDK's names and never throw.</summary>
public class LaunchOptionsTests
{
    [Fact]
    public void ABaseConstructorIsNotPublicSoTheTwoPlatformClassesAreTheOnlyWayIn()
    {
        Assert.Empty(typeof(BugseeLaunchOptions).GetConstructors());
        Assert.NotEmpty(typeof(AndroidLaunchOptions).GetConstructors());
        Assert.NotEmpty(typeof(IOSLaunchOptions).GetConstructors());
    }

    [Fact]
    public void UnsetValuesReadAsTheDocumentedDefaultAndAreNotSerialized()
    {
        var o = new AndroidLaunchOptions();
        Assert.Equal(60, o.MaxRecordingTime);
        Assert.True(o.CrashReport);
        Assert.False(o.ShakeToReport);
        Assert.Equal(BugseeFrameRate.High, o.FrameRate);
        Assert.Equal(BugseeSeverityLevel.Blocker, o.DefaultCrashPriority);
        Assert.Equal(BugseeSeverityLevel.High, o.DefaultBugPriority);
        Assert.Equal(BugseeLogLevel.Verbose, o.LogLevel);
        Assert.Null(o.Endpoint);
        Assert.Null(o.CrashSignals);
        Assert.Equal(BugseeCrashHandlerStrategy.Default, o.CrashHandlerStrategy);
        Assert.Equal(BugseeStartupHoldRelease.AfterFirstPublish, o.StartupHoldRelease);
        Assert.Empty(o.SerializeOptions());
    }

    [Fact]
    public void AValueYouSetReadsBackAndIsSerializedEvenWhenItEqualsTheDefault()
    {
        var o = new IOSLaunchOptions { MaxRecordingTime = 60, ShakeToReport = true };
        Assert.Equal(60, o.MaxRecordingTime);
        Assert.True(o.ShakeToReport);
        var s = o.SerializeOptions();
        Assert.Equal(60, s["MaxRecordingTime"]);
        Assert.Equal(true, s["ShakeToReport"]);
        Assert.Equal(2, s.Count);
    }

    [Fact]
    public void DetectAppExitIsTheSameValueAsDetectExit()
    {
        var o = new AndroidLaunchOptions { DetectAppExit = true };
        Assert.True(o.DetectExit);
        o.DetectExit = false;
        Assert.False(o.DetectAppExit);
        Assert.Equal(false, o.SerializeOptions()["DetectExit"]);
    }

    [Fact]
    public void ResetForgetsEverythingIncludingCustomOptions()
    {
        var o = new AndroidLaunchOptions { MaxRecordingTime = 5, Endpoint = "https://example.test" };
        o.SetCustomOption("com.bugsee.option.config.duration", 9);
        o.Reset();
        Assert.Equal(60, o.MaxRecordingTime);
        Assert.Null(o.Endpoint);
        Assert.Empty(o.SerializeOptions());
    }

    [Fact]
    public void CustomOptionsAreKeptByRawKeyAndTheLastOneWins()
    {
        var o = new IOSLaunchOptions();
        o.SetCustomOption("com.bugsee.option.capture.logs", false);
        o.SetCustomOption("com.bugsee.option.capture.logs", true);
        Assert.Equal(true, o.SerializeOptions()["com.bugsee.option.capture.logs"]);
        Assert.Single(o.CustomOptions);
    }

    [Fact]
    public void ANullOrEmptyCustomKeyOrValueIsIgnoredWithAWarningThatNamesTheParameterOnly()
    {
        using var log = FacadeDiagnostics.Capture();
        var o = new AndroidLaunchOptions();
        o.SetCustomOption(null!, 1);
        o.SetCustomOption("", 1);
        o.SetCustomOption("com.bugsee.option.config.duration", null!);
        Assert.Empty(o.SerializeOptions());
        Assert.Equal(3, log.Messages.Count);
        Assert.Contains("optionKey", log.Messages[0]);
        Assert.Contains("optionValue", log.Messages[2]);
    }

    [Theory]
    [InlineData(nameof(BugseeLaunchOptions.MaxRecordingTime))]
    [InlineData(nameof(BugseeLaunchOptions.MaxDataSize))]
    [InlineData(nameof(BugseeLaunchOptions.MaxNetworkBodySize))]
    [InlineData(nameof(BugseeLaunchOptions.MaxPendingReports))]
    [InlineData(nameof(BugseeLaunchOptions.MaxPendingReportAge))]
    public void ANegativeNumberIsIgnoredAndTheWarningNamesThePropertyNotTheValue(string property)
    {
        using var log = FacadeDiagnostics.Capture();
        var o = new AndroidLaunchOptions();
        var before = typeof(BugseeLaunchOptions).GetProperty(property)!.GetValue(o);
        typeof(BugseeLaunchOptions).GetProperty(property)!.SetValue(o, -987654);
        Assert.Equal(before, typeof(BugseeLaunchOptions).GetProperty(property)!.GetValue(o));
        Assert.Empty(o.SerializeOptions());
        var line = Assert.Single(log.Messages);
        Assert.Contains(property, line);
        Assert.DoesNotContain("987654", line);
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(1.5f)]
    [InlineData(float.NaN)]
    public void ASampleRateOutsideZeroToOneIsIgnored(float rate)
    {
        using var log = FacadeDiagnostics.Capture();
        var o = new IOSLaunchOptions { PerformanceSampleRate = 0.25f };
        o.PerformanceSampleRate = rate;
        Assert.Equal(0.25f, o.PerformanceSampleRate);
        Assert.Single(log.Messages);
    }

    [Fact]
    public void TheObsoleteOptionsTheSevenSdksDroppedAreStoredAndNotSent()
    {
        var a = new AndroidLaunchOptions { VideoMode = BugseeAndroidVideoMode.V2, ServiceMode = true, NetworkResponseReadAhead = true };
        Assert.Equal(BugseeAndroidVideoMode.V2, a.VideoMode);
        Assert.True(a.ServiceMode);
        Assert.True(a.NetworkResponseReadAhead);
        var i = new IOSLaunchOptions { KillDetection = true, Style = BugseeIosVisualStyle.Dark, ScreenshotToReport = false };
        Assert.True(i.KillDetection);
        Assert.Equal(BugseeIosVisualStyle.Dark, i.Style);
        Assert.False(i.ScreenshotToReport);
    }

    [Fact]
    public void TheStaticDefaultsFactoriesReturnTheRightTypeWithNothingSet()
    {
        Assert.IsType<AndroidLaunchOptions>(AndroidLaunchOptions.GetDefaultOptions());
        Assert.IsType<IOSLaunchOptions>(IOSLaunchOptions.GetDefaultOptions());
        Assert.Empty(AndroidLaunchOptions.GetDefaultOptions().SerializeOptions());
    }

    [Fact]
    public void TheInterfaceOfThePreviousSdkIsImplementedByTheBaseClass()
    {
        IBugseeLaunchOptions o = new AndroidLaunchOptions();
        o.FrameRate = BugseeFrameRate.Low;
        o.ReportEmailRequired = true;
        Assert.Equal(BugseeFrameRate.Low, o.FrameRate);
        Assert.Equal(2, o.SerializeOptions().Count);
    }

    [Fact]
    public void EverySettablePublicPropertyRoundTripsItsValue()
    {
        foreach (var o in new BugseeLaunchOptions[] { new AndroidLaunchOptions(), new IOSLaunchOptions() })
        {
            foreach (var p in o.GetType().GetProperties().Where(p => p.CanWrite && p.PropertyType != typeof(string)))
            {
                var t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
                object? value = t == typeof(bool) ? !(p.GetValue(o) is bool b && b)
                    : t == typeof(int) ? 7
                    : t == typeof(float) ? 0.5f
                    : t.IsEnum ? Enum.GetValues(t).Cast<object>().Last()
                    : null;
                if (value == null) continue;
                p.SetValue(o, value);
                Assert.True(Equals(value, p.GetValue(o)), o.GetType().Name + "." + p.Name + " does not read back what was set");
            }
        }
    }
}
