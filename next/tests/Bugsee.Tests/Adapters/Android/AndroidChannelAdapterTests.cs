using System;
using System.Collections.Generic;
using System.Linq;
using BugseePlugin.Internal.Adapters.Droid;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Tests.Channel;
using Xunit;

namespace BugseePlugin.Tests.Adapters.Android;

public class AndroidChannelAdapterTests
{
    private static AndroidChannelAdapter Adapter(FakeChannelNative native, ChannelCapabilities? caps = null)
        => new(() => native, caps ?? AndroidChannelCapabilityProbe.Probe(native.DeclaredMethods));

    [Fact]
    public void ModernSdkProbesEverything()
    {
        var caps = AndroidChannelCapabilityProbe.Probe(AndroidSignatures.Modern);
        Assert.Equal(ChannelCapabilities.Modern | ChannelCapabilities.WrapperReady, caps);
    }

    [Fact]
    public void SdkOlderThan750ProbesNothingAndNullIsNone()
    {
        Assert.Equal(ChannelCapabilities.None, AndroidChannelCapabilityProbe.Probe(AndroidSignatures.Old));
        Assert.Equal(ChannelCapabilities.None, AndroidChannelCapabilityProbe.Probe(null));
    }

    [Fact]
    public void AMethodWithTheRightNameButTheWrongArityDoesNotCount()
    {
        var caps = AndroidChannelCapabilityProbe.Probe(new[] { new AndroidMethodSignature("log", 4), new AndroidMethodSignature("addBreadcrumb", 1) });
        Assert.Equal(ChannelCapabilities.None, caps);
    }

    [Fact]
    public void LogLinesAreStampedWithTheSdkClockAndUseTheFiveArgumentForm()
    {
        var native = new FakeChannelNative { Clock = 7777 };
        var holder = new ChannelHolder();
        holder.OnChannelAvailable(Adapter(native));
        holder.SetStatus(SdkStatus.Launched);
        var time = new ManualTime();
        var submitter = new LogSubmitter(holder, new FilterPipeline<LogEvent>(time, _ => { }));

        submitter.Log("tag", "hello", LogLevel.Warning, LogSource.StdOut);

        var log = Assert.Single(native.Logs);
        Assert.Equal(7777L, log.Timestamp);
        Assert.Equal("log5", native.Calls.Single());
        Assert.Equal(LogSource.StdOut, log.Source);
    }

    [Fact]
    public void OldSdkLogFallsBackToTheFourArgumentFormEvenIfAskedForFive()
    {
        var native = new FakeChannelNative { DeclaredMethods = AndroidSignatures.Old };
        var adapter = Adapter(native);
        adapter.Log("t", "m", LogLevel.Info, LogSource.Custom, 123);
        Assert.Equal("log4", native.Calls.Single());
    }

    [Fact]
    public void LogThroughTheHolderOnAnOldSdkUsesFourArgumentsAndNoClock()
    {
        var native = new FakeChannelNative { DeclaredMethods = AndroidSignatures.Old };
        var holder = new ChannelHolder();
        holder.OnChannelAvailable(Adapter(native));
        holder.SetStatus(SdkStatus.Launched);
        var submitter = new LogSubmitter(holder, new FilterPipeline<LogEvent>(new ManualTime(), _ => { }));
        submitter.Log("t", "m", LogLevel.Info, LogSource.Custom);
        Assert.Equal("log4", native.Calls.Single());
    }

    [Fact]
    public void NetworkEventsAlwaysReachNativeWithRequiresFilteringTrue()
    {
        var native = new FakeChannelNative();
        var holder = new ChannelHolder();
        holder.OnChannelAvailable(Adapter(native));
        holder.SetStatus(SdkStatus.Launched);
        var submitter = new NetworkSubmitter(holder, new FilterPipeline<NetworkEventRecord>(new ManualTime(), _ => { }));

        submitter.Add(new NetworkEventRecord("id-1", "GET", "https://example.invalid/a", "RequestStarted", 0, null, null, "héllo", 5));

        var (spec, requires) = Assert.Single(native.Network);
        Assert.True(requires);
        Assert.Equal("before", spec.StageWire);
        Assert.Equal("id-1", spec.Id);
        Assert.Equal(AndroidSpecs.NetworkMechanism, spec.Mechanism);
        Assert.Equal(6, spec.BodyByteSize); // UTF-8 bytes, not chars
    }

    [Fact]
    public void ANetworkEventWithAnUnknownStageIsRejectedWithoutTheValueInTheMessage()
    {
        var native = new FakeChannelNative();
        var adapter = Adapter(native);
        var record = new NetworkEventRecord("secret-id", "GET", "https://example.invalid/secret-path", "bogus-stage", 0, null, null, null, 0);
        var error = Assert.Throws<ArgumentException>(() => adapter.AddNetworkEvent(record, true));
        Assert.DoesNotContain("bogus-stage", error.Message);
        Assert.DoesNotContain("secret", error.Message);
        Assert.Empty(native.Network);
    }

    [Fact]
    public void BreadcrumbRequiresFilteringTravelsOnAModernSdk()
    {
        var native = new FakeChannelNative();
        var adapter = Adapter(native);
        adapter.AddBreadcrumb(new BreadcrumbRecord("cat", "manual", "text", "info", null, 42), true);
        adapter.AddBreadcrumb(new BreadcrumbRecord("cat", "manual", "text", "info", null, 42), false);
        Assert.Equal(new bool?[] { true, false }, native.Crumbs.Select(c => c.RequiresFiltering));
        Assert.Equal("INFO", native.Crumbs[0].Spec.LevelName);
        Assert.Equal("text", native.Crumbs[0].Spec.Text);
        Assert.Equal(42, native.Crumbs[0].Spec.TimestampMillis);
    }

    [Fact]
    public void OnAnOldSdkBothBreadcrumbFlagsDegradeToTheOneArgumentForm()
    {
        var native = new FakeChannelNative { DeclaredMethods = AndroidSignatures.Old };
        var adapter = Adapter(native);
        adapter.AddBreadcrumb(T.Crumb("a"), true);
        adapter.AddBreadcrumb(T.Crumb("b"), false);
        Assert.Equal(new[] { "crumb1", "crumb1" }, native.Calls);
    }

    [Fact]
    public void BreadcrumbDataKeepsOnlyScalarsAndNeverStringifiesObjects()
    {
        var data = new Dictionary<string, object?>
        {
            ["s"] = "v", ["b"] = true, ["i"] = 3, ["d"] = 1.5, ["o"] = new object(), ["n"] = null, [""] = "x",
        };
        var spec = AndroidSpecs.ToSpec(new BreadcrumbRecord("c", "t", "m", null, data, 0));
        Assert.Equal(new[] { "b", "d", "i", "s" }, spec.Data!.Keys.OrderBy(k => k));
        Assert.Equal(3L, spec.Data["i"]);
        Assert.Null(spec.LevelName);
    }

    [Fact]
    public void ClockComesFromTheSdkAndIsNeverFromTheSystem()
    {
        var native = new FakeChannelNative { Clock = 424242 };
        var adapter = Adapter(native);
        Assert.Equal(424242, adapter.CurrentTimeMillis());
        Assert.True(SdkClock.TryRead(adapter, out var now));
        Assert.Equal(424242, now);
    }

    [Fact]
    public void OldSdkHasNoClockSoItemsAreStampedMinusOne()
    {
        var native = new FakeChannelNative { DeclaredMethods = AndroidSignatures.Old };
        Assert.Equal(ChannelConstants.TimestampNow, SdkClock.StampAtProduction(Adapter(native), new ManualTime(), out _));
    }

    [Fact]
    public void TheNativeChannelIsResolvedOnEveryCallSoASupersededChannelIsNeverUsed()
    {
        var first = new FakeChannelNative();
        var second = new FakeChannelNative();
        var current = first;
        var adapter = new AndroidChannelAdapter(() => current, ChannelCapabilities.Modern);
        adapter.Log("t", "one", LogLevel.Info, LogSource.Custom, 1);
        current = second;
        adapter.Log("t", "two", LogLevel.Info, LogSource.Custom, 2);
        Assert.Single(first.Logs);
        Assert.Single(second.Logs);
    }

    [Fact]
    public void ACallWithNoNativeChannelThrowsAFixedMessage()
    {
        var adapter = new AndroidChannelAdapter(() => null, ChannelCapabilities.Modern);
        var error = Assert.Throws<InvalidOperationException>(() => adapter.Log("t", "private text", LogLevel.Info, LogSource.Custom));
        Assert.DoesNotContain("private text", error.Message);
    }

    [Fact]
    public void ANativeFailureDropsOnlyThatItemAndKeepsNoMessage()
    {
        var native = new FakeChannelNative { ThrowOnLog = true };
        var holder = new ChannelHolder();
        holder.OnChannelAvailable(Adapter(native));
        holder.SetStatus(SdkStatus.Launched);
        var submitter = new LogSubmitter(holder, new FilterPipeline<LogEvent>(new ManualTime(), _ => { }));
        submitter.Log("t", "m", LogLevel.Info, LogSource.Custom);
        Assert.Equal(1, holder.SendFailureCount);
        native.ThrowOnLog = false;
        submitter.Log("t", "m2", LogLevel.Info, LogSource.Custom);
        Assert.Single(native.Logs);
    }

    [Fact]
    public void WrapperReadyIsGatedByTheProbe()
    {
        var modern = new FakeChannelNative();
        Adapter(modern).OnWrapperReady();
        Assert.Equal(1, modern.ReadyCalls);

        var old = new FakeChannelNative { DeclaredMethods = AndroidSignatures.Old };
        Adapter(old).OnWrapperReady();
        Assert.Equal(0, old.ReadyCalls);
    }
}
