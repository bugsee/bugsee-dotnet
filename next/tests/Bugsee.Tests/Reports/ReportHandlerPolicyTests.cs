using System;
using System.Linq;
using BugseePlugin.Internal.Reports;
using BugseePlugin.Internal.Safety;
using Xunit;

namespace BugseePlugin.Tests.Reports;

public class ReportHandlerPolicyTests
{
    [Fact]
    public void EveryPlatformPathPairHasExactlyOneRow()
    {
        foreach (var platform in Enum.GetValues<NativePlatform>())
        {
            foreach (var path in Enum.GetValues<ReportPath>())
            {
                Assert.Single(ReportHandlerPolicy.Rows, r => r.Platform == platform && r.Path == path);
            }
        }
    }

    [Fact]
    public void BudgetsMatchTheSdkConstants()
    {
        // Android ReportHandlerCallbackTimeout=30, HANDLER_CHAIN_CAP_MILLIS=60_000, TERMINATING_HANDLER_CAP_MILLIS=3000;
        // iOS kBGSReportHandlerCallbackTimeoutSeconds 30, ...ChainTimeoutSeconds 60, kBGSBoundedReportHandlerCapSeconds 3.
        foreach (var p in new[] { NativePlatform.Android, NativePlatform.Ios })
        {
            var live = ReportHandlerPolicy.Get(p, ReportPath.Live);
            Assert.Equal(TimeSpan.FromSeconds(30), live.PerHandlerBudget);
            Assert.Equal(TimeSpan.FromSeconds(60), live.ChainBudget);
        }
        Assert.Equal(TimeSpan.FromSeconds(3), ReportHandlerPolicy.Get(NativePlatform.Ios, ReportPath.Recovered).PerHandlerBudget);
        Assert.Equal(TimeSpan.FromSeconds(3), ReportHandlerPolicy.Get(NativePlatform.Android, ReportPath.EarlyCrashRecovery).PerHandlerBudget);
    }

    [Fact]
    public void LiveHandlersAreOffMainOnBothPlatforms()
    {
        // iOS 7.2.0 (bugsee-cocoa#135): live handlers moved from the main thread to a serial background queue of the SDK.
        Assert.Equal(HandlerThread.DedicatedHandlerThread, ReportHandlerPolicy.Get(NativePlatform.Android, ReportPath.Live).Thread);
        Assert.Equal(HandlerThread.SerialBackgroundQueue, ReportHandlerPolicy.Get(NativePlatform.Ios, ReportPath.Live).Thread);
    }

    [Fact]
    public void IsTerminatingIsFalseOnEveryRecoveredPath()
    {
        // 8.2.3: false on both platforms for a recovered report.
        foreach (var p in new[] { NativePlatform.Android, NativePlatform.Ios })
        {
            Assert.False(ReportHandlerPolicy.Get(p, ReportPath.Recovered).IsTerminating);
            Assert.False(ReportHandlerPolicy.Get(p, ReportPath.EarlyCrashRecovery).IsTerminating);
        }
    }

    [Fact]
    public void AndroidRecoveredOnLiveThreadIsForwardedButBoundedEarlyRecoveryIsNot()
    {
        Assert.True(ReportHandlerPolicy.ShouldRoundTripToManaged(NativePlatform.Android, ReportPath.Recovered, false));
        Assert.False(ReportHandlerPolicy.ShouldRoundTripToManaged(NativePlatform.Android, ReportPath.EarlyCrashRecovery, false));
        Assert.False(ReportHandlerPolicy.Get(NativePlatform.Android, ReportPath.EarlyCrashRecovery).SdkWaitsForCompletion);
    }

    [Fact]
    public void IosRecoveredEditsCountInsideTheCapAfterTheBeta6Fix()
    {
        // iOS sync report 8.1: the "1 run in 5" race is fixed in 7.0.0-beta6 (source-read, 18fbad44). The row must NOT
        // describe it as a coin flip; it is also not "waited for": the SDK does not wait for the completion.
        var row = ReportHandlerPolicy.Get(NativePlatform.Ios, ReportPath.Recovered);
        Assert.Equal(EditDelivery.WithinCapOnly, row.Edits);
        Assert.False(row.SdkWaitsForCompletion);
        Assert.True(row.RoundTripToManaged);
        Assert.Contains("beta6", row.Note);
        Assert.DoesNotContain("coin flip", row.Note);
    }

    [Theory]
    [InlineData(NativePlatform.Android, ReportPath.Live)]
    [InlineData(NativePlatform.Android, ReportPath.Recovered)]
    [InlineData(NativePlatform.Ios, ReportPath.Live)]
    [InlineData(NativePlatform.Ios, ReportPath.Recovered)]
    public void NeverRoundTripWhenTheProcessIsTerminatingWhateverTheRowSays(object platform, object path)
    {
        // object parameters: the enums are internal, a public test method cannot name them.
        Assert.False(ReportHandlerPolicy.ShouldRoundTripToManaged((NativePlatform)platform, (ReportPath)path, isTerminating: true));
    }

    [Fact]
    public void UnmappedPathNeverRoundTripsAndDoesNotThrow()
    {
        Assert.False(ReportHandlerPolicy.ShouldRoundTripToManaged(NativePlatform.Android, (ReportPath)999, false));
        Assert.False(ReportHandlerPolicy.ShouldRoundTripToManaged(NativePlatform.Ios, (ReportPath)(-1), false));
    }

    [Fact]
    public void DyingProcessNeverRoundTrips()
    {
        Assert.False(ReportHandlerPolicy.ShouldRoundTripToManaged(NativePlatform.Android, ReportPath.DyingProcess, true));
        Assert.False(ReportHandlerPolicy.ShouldRoundTripToManaged(NativePlatform.Android, ReportPath.DyingProcess, false));
        Assert.Equal(HandlerThread.NoProducer, ReportHandlerPolicy.Get(NativePlatform.Ios, ReportPath.DyingProcess).Thread);
    }

    [Fact]
    public void AndroidPathIsClassifiedByThreadNameAndUnknownIsNull()
    {
        Assert.Equal(ReportPath.Live, ReportHandlerPolicy.ClassifyAndroidThread("BugseeReportHandlerThread"));
        Assert.Equal(ReportPath.EarlyCrashRecovery, ReportHandlerPolicy.ClassifyAndroidThread("bugsee-report-handler-bounded"));
        Assert.Null(ReportHandlerPolicy.ClassifyAndroidThread("main"));
        Assert.Null(ReportHandlerPolicy.ClassifyAndroidThread(null));
        Assert.Null(ReportHandlerPolicy.ClassifyAndroidThread("bugseereporthandlerthread"));
    }

    [Fact]
    public void IosLiveNoteSaysAHangReportsHandlerRunsWhileMainIsBlocked()
    {
        var note = ReportHandlerPolicy.Get(NativePlatform.Ios, ReportPath.Live).Note;
        Assert.Contains("hang", note);
        Assert.DoesNotContain("Cannot run while", note);
        Assert.Contains("reportHandlerCompletionAwaited", note);
    }
}
