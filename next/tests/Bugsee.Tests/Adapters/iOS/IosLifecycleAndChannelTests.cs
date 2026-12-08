using System.Collections.Generic;
using BugseePlugin.Internal.Adapters.Ios;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Identity;
using BugseePlugin.Internal.Lifecycle;
using Xunit;

namespace BugseePlugin.Tests.Adapters.Ios;

public class IosLifecycleAndChannelTests
{
    private static void Event(FakeIosBridge b, string name, object? data = null) => b.Callbacks!.OnLifecycleEvent(name, data);

    [Fact]
    public void StartInstallsCallbacksAfterRegistrationAndIsIdempotent()
    {
        var bridge = new FakeIosBridge();
        var core = IosT.Core(bridge);
        core.Start();
        core.Start();
        Assert.Equal(new[] { "ensure", "callbacks" }, bridge.Order);
        Assert.True(core.IsStarted);
        Assert.NotNull(core.Channel.Current);
    }

    [Fact]
    public void AFailedRegistrationLeavesTheAdapterNotStartedSoARetryWorks()
    {
        var bridge = new FakeIosBridge { ThrowOnEnsure = new System.InvalidOperationException("boom") };
        var core = IosT.Core(bridge);
        Assert.Throws<System.InvalidOperationException>(() => core.Start());
        Assert.False(core.IsStarted);
        Assert.Null(bridge.Callbacks);

        bridge.ThrowOnEnsure = null;
        core.Start();
        Assert.True(core.IsStarted);
        Assert.NotNull(bridge.Callbacks);
    }

    [Fact]
    public void LifecycleEventsDriveTheStatusAndUnknownNamesAreStillForwarded()
    {
        var bridge = new FakeIosBridge();
        var core = IosT.Core(bridge);
        var seen = new List<string>();
        core.Lifecycle.Subscribe(e => seen.Add(e.Name + ":" + e.IsKnown));
        core.Start();

        Event(bridge, "Launching");
        Assert.Equal(SdkStatus.Launching, core.Channel.Status);
        Event(bridge, "Launched");
        Assert.Equal(SdkStatus.Launched, core.Channel.Status);
        Event(bridge, "FutureEvent");
        Event(bridge, "Stopping");
        Event(bridge, "Stopped");
        Assert.Equal(SdkStatus.Stopped, core.Channel.Status);
        Assert.Contains("FutureEvent:False", seen);
    }

    [Fact]
    public void StatusIsSeededFromTheSourceWhenTheEventWasMissed()
    {
        var core = IosT.Core(status: new FakeStatusSource { Value = SdkStatus.Launched });
        core.Start();
        Assert.Equal(SdkStatus.Launched, core.Channel.Status);
    }

    [Fact]
    public void NoSourceAnswerLeavesNotLaunched()
    {
        var core = IosT.Core(status: new FakeStatusSource { Value = null });
        core.Start();
        Assert.Equal(SdkStatus.NotLaunched, core.Channel.Status);
    }

    [Fact]
    public void NetworkEventsAreHeldUntilLaunchedButLogsAndBreadcrumbsGoOnLaunching()
    {
        var bridge = new FakeIosBridge();
        var core = IosT.Core(bridge);
        core.Start();
        Event(bridge, "Launching");

        core.Channel.Submit(SubmissionKind.Network, c => c.AddNetworkEvent(IosT.Net("n1"), true));
        core.Channel.Submit(SubmissionKind.Log, c => c.Log("t", "line", LogLevel.Info, LogSource.Custom));
        core.Channel.Submit(SubmissionKind.Breadcrumb, c => c.AddBreadcrumb(IosT.Crumb("c"), true));

        var native = bridge.Channel!;
        Assert.Empty(native.Network);
        Assert.Single(native.Logs);
        Assert.Single(native.Crumbs);
        Assert.Equal(1, core.Channel.BufferedCount(SubmissionKind.Network));

        Event(bridge, "Launched");
        Assert.Single(native.Network);
        Assert.Equal(0, core.Channel.BufferedCount(SubmissionKind.Network));
    }

    [Fact]
    public void ItemsProducedBeforeTheStatusIsKnownAreKeptAndSentOnLaunching()
    {
        var bridge = new FakeIosBridge();
        var core = IosT.Core(bridge);
        core.Start();
        core.Channel.Submit(SubmissionKind.Log, c => c.Log(null, "early", LogLevel.Info, LogSource.Custom));
        Assert.Empty(bridge.Channel!.Logs);
        Event(bridge, "Launching");
        Assert.Single(bridge.Channel.Logs);
    }

    [Fact]
    public void ChannelIsReadFromTheBridgeOnEveryCallNeverCached()
    {
        var bridge = new FakeIosBridge { Channel = new FakeIosChannelNative { Id = 1 } };
        var core = IosT.Core(bridge);
        core.Start();
        Event(bridge, "Launched");
        var first = bridge.Channel;
        core.NativeChannel.Log(null, "a", LogLevel.Info, LogSource.Custom);
        var second = new FakeIosChannelNative { Id = 2 };
        bridge.Channel = second; // re-registration minted a new native channel
        core.NativeChannel.Log(null, "b", LogLevel.Info, LogSource.Custom);
        Assert.Single(first!.Logs);
        Assert.Single(second.Logs);
    }

    [Fact]
    public void NoNativeChannelYetKeepsTheHolderEmptyAndBuffersInstead()
    {
        var bridge = new FakeIosBridge { Channel = null };
        var core = IosT.Core(bridge);
        core.Start();
        Assert.Null(core.Channel.Current);
        core.Channel.Submit(SubmissionKind.Log, c => c.Log(null, "x", LogLevel.Info, LogSource.Custom));
        Assert.Equal(1, core.Channel.BufferedCount(SubmissionKind.Log));
    }

    [Fact]
    public void NetworkEventsAlwaysCrossWithRequiresFilteringTrue()
    {
        var bridge = new FakeIosBridge();
        var core = IosT.Core(bridge);
        core.Start();
        core.NativeChannel.AddNetworkEvent(IosT.Net("n"), false);
        core.NativeChannel.AddNetworkEvent(IosT.Net("m"), true);
        Assert.All(bridge.Channel!.Network, n => Assert.True(n.RequiresFiltering));
        Assert.Equal(2, bridge.Channel.Network.Count);
    }

    [Fact]
    public void NetworkEventWithAnUnknownOrMissingStageIsRejectedNotInvented()
    {
        var bridge = new FakeIosBridge();
        var core = IosT.Core(bridge);
        core.Start();
        core.NativeChannel.AddNetworkEvent(IosT.Net("a", null), true);
        core.NativeChannel.AddNetworkEvent(IosT.Net("b", "weird"), true);
        Assert.Empty(bridge.Channel!.Network);
        Assert.Equal(2, core.NativeChannel.RejectedNetworkEventCount);
    }

    [Fact]
    public void NetworkEventMapsStageBodyAndSize()
    {
        var bridge = new FakeIosBridge();
        var core = IosT.Core(bridge);
        core.Start();
        core.NativeChannel.AddNetworkEvent(IosT.Net("a", "BEGIN"), true);
        var sent = bridge.Channel!.Network[0].Event;
        Assert.Equal("before", sent.EventType);
        Assert.Equal(new byte[] { (byte)'b', (byte)'o', (byte)'d', (byte)'y' }, sent.Body);
        Assert.Equal(4, sent.DataSize);
        Assert.Equal(200, sent.ResponseCode);
    }

    [Fact]
    public void LogForwardsToTheTimestampedFormWithNowForTheFourArgumentCall()
    {
        var bridge = new FakeIosBridge();
        var core = IosT.Core(bridge);
        core.Start();
        core.NativeChannel.Log("tag", "m", null, LogSource.StdErr);
        core.NativeChannel.Log("tag", "n", LogLevel.Error, LogSource.Custom, 1234);
        core.NativeChannel.Log("tag", null, LogLevel.Error, LogSource.Custom, 1234);
        var logs = bridge.Channel!.Logs;
        Assert.Equal(2, logs.Count);
        Assert.Equal(ChannelConstants.TimestampNow, logs[0].Ts);
        Assert.Equal(LogLevel.Info, logs[0].Level);
        Assert.Equal(1234, logs[1].Ts);
    }

    [Fact]
    public void BreadcrumbLevelIsMappedByNameToTheIosNumbers()
    {
        var bridge = new FakeIosBridge();
        var core = IosT.Core(bridge);
        core.Start();
        core.NativeChannel.AddBreadcrumb(IosT.Crumb("w", "warning"), true);
        core.NativeChannel.AddBreadcrumb(IosT.Crumb("f", "fatal"), false);
        core.NativeChannel.AddBreadcrumb(IosT.Crumb("none", null), true);
        core.NativeChannel.AddBreadcrumb(IosT.Crumb("bad", "verbose"), true);
        var crumbs = bridge.Channel!.Crumbs;
        Assert.Equal(3, crumbs.Count);
        Assert.Equal(2, crumbs[0].Crumb.Level);   // BugseeLogLevelWarning
        Assert.Equal("w", crumbs[0].Crumb.Text);
        Assert.Equal("cat", crumbs[0].Crumb.Category);
        Assert.Equal(1, crumbs[1].Crumb.Level);   // fatal is stored as error
        Assert.False(crumbs[1].RequiresFiltering);
        Assert.Equal(3, crumbs[2].Crumb.Level);   // none: info
        Assert.Equal(1, core.NativeChannel.RejectedBreadcrumbCount);
    }

    [Fact]
    public void BreadcrumbWithoutAUsableStampAsksTheSdkToStampItAndAPositiveStampPassesUnchanged()
    {
        var bridge = new FakeIosBridge();
        var core = IosT.Core(bridge);
        core.Start();
        core.NativeChannel.AddBreadcrumb(IosT.Crumb("zero", "info", 0), true);
        core.NativeChannel.AddBreadcrumb(IosT.Crumb("neg", "info", -5), true);
        core.NativeChannel.AddBreadcrumb(IosT.Crumb("ok", "info", 1700000000123), true);
        var crumbs = bridge.Channel!.Crumbs;
        Assert.True(crumbs[0].Crumb.UseSdkStamp);
        Assert.True(crumbs[1].Crumb.UseSdkStamp);
        Assert.False(crumbs[2].Crumb.UseSdkStamp);
        Assert.Equal(1700000000123, crumbs[2].Crumb.TimestampMillis);
    }

    [Fact]
    public void BreadcrumbDataKeepsOnlyScalarsAndNeverStringifiesObjects()
    {
        var data = new Dictionary<string, object?>
        {
            ["s"] = "x", ["i"] = 3, ["d"] = 1.5, ["nan"] = double.NaN, ["o"] = new object(), ["n"] = null, ["b"] = true,
        };
        var cleaned = IosEventMapping.SanitizeData(data)!;
        Assert.Equal(new[] { "b", "d", "i", "n", "s" }, new SortedSet<string>(cleaned.Keys));
    }

    [Fact]
    public void CapabilitiesFollowTheNativeProbeAndNeverClaimWrapperReady()
    {
        var bridge = new FakeIosBridge();
        var core = IosT.Core(bridge);
        core.Start();
        Assert.Equal(ChannelCapabilities.Modern, core.NativeChannel.Capabilities);
        Assert.True(core.NativeChannel.Platform.HoldsNetworkUntilLaunched);
        Assert.True(core.NativeChannel.Platform.NativeNetworkFactoryReturnsNull);
        bridge.Channel!.SupportsCurrentTimeMillis = false;
        Assert.Equal(ChannelCapabilities.Modern & ~ChannelCapabilities.CurrentTimeMillis, core.NativeChannel.Capabilities);
        bridge.Channel = null;
        Assert.Equal(ChannelCapabilities.None, core.NativeChannel.Capabilities);
    }

    [Fact]
    public void WrapperTypeMismatchIsFlaggedWithoutThrowing()
    {
        var core = IosT.Core(new FakeIosBridge { WrapperType = "DOTNET" });
        core.Start();
        Assert.True(core.WrapperTypeMismatch);
        var ok = IosT.Core(new FakeIosBridge());
        ok.Start();
        Assert.False(ok.WrapperTypeMismatch);
    }

    [Fact]
    public void IdentityStartsFromTheGlueVersionAndRefinementKeepsTheTypeAndDropsNonStrings()
    {
        var bridge = new FakeIosBridge { WrapperVersion = "1.2.3" };
        var core = IosT.Core(bridge);
        core.Start();
        Assert.Equal("1.2.3", core.Identity.Current.Version);
        Assert.Equal(WrapperIdentity.Unknown, core.Identity.Current.Build);

        var next = core.RefineIdentity("b9", new Dictionary<string, object?> { ["os"] = "ios", ["n"] = 5 });
        Assert.Equal("dotnet", next.Type);
        Assert.Equal("1.2.3", next.Version);
        Assert.Equal("b9", bridge.Refined!.Value.Build);
        Assert.Equal(new[] { "os" }, new List<string>(bridge.Refined.Value.Context!.Keys));
        // refinement never registers again: no second channel
        Assert.Equal(1, bridge.EnsureRegisteredCalls);
    }
}

public class IosDeleteForwardTests
{
    [Fact]
    public void DeleteForwardsTheFlagsAndTheCompletion()
    {
        var bridge = new FakeIosBridge();
        var core = IosT.Core(bridge);
        var results = new List<bool>();
        core.DeleteCollectedData(true, false, results.Add);
        Assert.Equal((true, false), bridge.Deleted);
        bridge.DeleteCompletion!(true);
        Assert.Equal(new[] { true }, results);
    }

    [Fact]
    public void ACompletionThatThrowsNeverReachesTheSdkThread()
    {
        var bridge = new FakeIosBridge();
        var core = IosT.Core(bridge);
        core.DeleteCollectedData(false, false, _ => throw new System.InvalidOperationException("x"));
        bridge.DeleteCompletion!(false);
    }

    [Fact]
    public void ANativeThrowIsReportedAsFailureNotThrown()
    {
        var bridge = new FakeIosBridge { ThrowOnDelete = new System.InvalidOperationException("SECRET") };
        var core = IosT.Core(bridge);
        var results = new List<bool>();
        core.DeleteCollectedData(false, false, results.Add);
        Assert.Equal(new[] { false }, results);
    }
}
