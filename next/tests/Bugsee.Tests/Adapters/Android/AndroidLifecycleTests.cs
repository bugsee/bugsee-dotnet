using System;
using System.Linq;
using BugseePlugin.Internal.Adapters.Droid;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Tests.Channel;
using Xunit;

namespace BugseePlugin.Tests.Adapters.Android;

public class AndroidLifecycleTests
{
    private static LogSubmitter LogsOf(Harness h)
        => new(h.Holder, new FilterPipeline<LogEvent>(new ManualTime(), _ => { }));

    [Theory]
    [InlineData("Launching", "Launching")]
    [InlineData("Launched", "Launched")]
    [InlineData("Stopping", "Stopping")]
    [InlineData("Stopped", "Stopped")]
    public void StatusNamesMapToTheManagedStatus(string name, string expected)
        => Assert.Equal(Enum.Parse<SdkStatus>(expected), AndroidStatusSeeder.FromNativeName(name));

    [Fact]
    public void EveryPinnedSdkStatusConstantMapsAndNothingElseDoes()
    {
        var sdk = NamesFixture.Of("BugseeStatus");
        Assert.Equal(4, sdk.Count);
        foreach (var name in sdk) Assert.NotNull(AndroidStatusSeeder.FromNativeName(name));
        var mapped = Enum.GetValues<SdkStatus>().Where(x => sdk.Contains(x.ToString())).ToList();
        Assert.Equal(sdk.Count, mapped.Count);
    }

    [Fact]
    public void AFailingChannelAttachStillUpdatesTheStatus()
    {
        var h = new Harness(withChannel: false);
        h.Core.EnsureStarted();
        h.Native.ThrowOnGetChannel = true;
        h.Native.Delegate!.OnLifecycleEvent("Launched", null);
        Assert.Equal(SdkStatus.Launched, h.Holder.Status);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("launched")]
    [InlineData("BlackoutStarted")]
    public void UnknownStatusNamesDoNotSeed(string? name) => Assert.Null(AndroidStatusSeeder.FromNativeName(name));

    [Fact]
    public void StartingAfterTheSdkLaunchedSeedsLaunchedFromTheSdkGetter()
    {
        var h = new Harness();
        h.Native.StatusName = "Launched";
        Assert.Equal(SdkStatus.NotLaunched, h.Holder.Status);

        h.Core.EnsureStarted();

        Assert.Equal(SdkStatus.Launched, h.Holder.Status);
    }

    [Fact]
    public void ItemsProducedBeforeStartAreFlushedOnceTheSeedLandsWithTheirOwnStamp()
    {
        var h = new Harness();
        h.Native.StatusName = "Launched";
        h.Channel.Clock = 9000;
        var logs = LogsOf(h);
        logs.Log("t", "early", LogLevel.Info, LogSource.Custom, 1234); // produced before any channel or status existed
        Assert.Empty(h.Channel.Logs);

        h.Core.EnsureStarted();

        var log = Assert.Single(h.Channel.Logs);
        Assert.Equal("early", log.Message);
        Assert.Equal(1234L, log.Timestamp);
    }

    [Fact]
    public void TheDelegateIsAttachedBeforeTheStatusIsRead()
    {
        var h = new Harness();
        h.Native.StatusName = "Launching";
        h.Core.EnsureStarted();
        Assert.True(h.Native.Order.IndexOf("delegate") < h.Native.Order.IndexOf("status"));
        Assert.Same(h.Core, h.Native.Delegate);
    }

    [Fact]
    public void StartingTwiceAttachesOnceAndDoesNotRegressAnEventDrivenStatus()
    {
        var h = new Harness();
        h.Native.StatusName = "Launching";
        h.Core.EnsureStarted();
        h.Core.OnLifecycleEvent("com.bugsee.lifecycle.Launched", null);
        Assert.Equal(SdkStatus.Launched, h.Holder.Status);

        h.Core.EnsureStarted(); // would read the stale "Launching"

        Assert.Equal(1, h.Native.DelegateSets);
        Assert.Equal(SdkStatus.Launched, h.Holder.Status);
    }

    [Fact]
    public void ASeedNeverOverwritesARealTransitionThatAlreadyArrived()
    {
        var holder = new ChannelHolder();
        var native = new FakeWrapperNative { StatusName = "Launching" };
        var seeder = new AndroidStatusSeeder(holder);
        seeder.OnEvent(LifecycleDispatcher.Classify("Launched", null));
        Assert.False(seeder.Seed(native));
        Assert.Equal(SdkStatus.Launched, holder.Status);
    }

    [Fact]
    public void ANonTransitionEventDoesNotBlockTheSeed()
    {
        var holder = new ChannelHolder();
        var native = new FakeWrapperNative { StatusName = "Launched" };
        var seeder = new AndroidStatusSeeder(holder);
        seeder.OnEvent(LifecycleDispatcher.Classify("BlackoutStarted", null));
        Assert.True(seeder.Seed(native));
        Assert.Equal(SdkStatus.Launched, holder.Status);
    }

    [Fact]
    public void AnEventThatRacesTheSeedWrite_Wins()
    {
        var holder = new ChannelHolder();
        var native = new FakeWrapperNative { StatusName = "Launching" };
        var seeder = new AndroidStatusSeeder(holder);
        // The Launched event lands completely after the seed decided to apply "Launching" and before it wrote it.
        seeder.BetweenCheckAndWrite = () => seeder.OnEvent(LifecycleDispatcher.Classify("Launched", null));
        Assert.True(seeder.Seed(native));
        Assert.Equal(SdkStatus.Launched, holder.Status);
    }

    [Fact]
    public void ANewerEventBetweenTheReadAndTheReapply_IsNotOverwritten()
    {
        var holder = new ChannelHolder();
        var native = new FakeWrapperNative { StatusName = "Launching" };
        var seeder = new AndroidStatusSeeder(holder);
        seeder.BetweenCheckAndWrite = () => seeder.OnEvent(LifecycleDispatcher.Classify("Launched", null));
        var fired = false;
        seeder.BeforeReapply = () =>
        {
            if (fired) return;
            fired = true;
            seeder.OnEvent(LifecycleDispatcher.Classify("Stopped", null));
        };
        Assert.True(seeder.Seed(native));
        Assert.Equal(SdkStatus.Stopped, holder.Status);
    }

    [Fact]
    public void AThrowingStatusGetterDoesNotBreakStartup()
    {
        var h = new Harness();
        h.Native.ThrowOnStatus = true;
        h.Core.EnsureStarted();
        Assert.Equal(SdkStatus.NotLaunched, h.Holder.Status);
        Assert.True(h.Core.HasChannel);
    }

    [Fact]
    public void LifecycleEventsReachSubscribersWithThePrefixStrippedOnce()
    {
        var h = new Harness();
        var seen = new System.Collections.Generic.List<string>();
        h.Lifecycle.Subscribe(e => seen.Add(e.Name));
        h.Core.OnLifecycleEvent("com.bugsee.lifecycle.Launched", null);
        h.Core.OnLifecycleEvent("Custom.Thing", null);
        Assert.Equal(new[] { "Launched", "Custom.Thing" }, seen);
    }

    [Fact]
    public void ALifecycleEventUpdatesTheHolderStatusBeforeSubscribersRun()
    {
        var h = new Harness();
        h.Core.EnsureStarted();
        SdkStatus? seenByAsubscriber = null;
        h.Lifecycle.Subscribe(_ => seenByAsubscriber = h.Holder.Status);
        h.Core.OnLifecycleEvent("Launched", null);
        Assert.Equal(SdkStatus.Launched, seenByAsubscriber);
    }

    [Fact]
    public void ALateChannelIsAttachedByTheNextLifecycleEventAndBufferedItemsFlush()
    {
        var h = new Harness(withChannel: false);
        h.Core.EnsureStarted();
        Assert.False(h.Core.HasChannel);
        LogsOf(h).Log("t", "queued", LogLevel.Info, LogSource.Custom, 5);

        h.Native.Channel = h.Channel; // the SDK delivered it after we started
        h.Core.OnLifecycleEvent("Launched", null);

        Assert.True(h.Core.HasChannel);
        Assert.Equal("queued", Assert.Single(h.Channel.Logs).Message);
    }

    [Fact]
    public void TheProbeRunsOnAttachAndTheResultIsExposed()
    {
        var h = new Harness();
        h.Channel.DeclaredMethods = AndroidSignatures.Old;
        h.Core.EnsureStarted();
        Assert.Equal(ChannelCapabilities.None, h.Core.Capabilities);
    }

    [Fact]
    public void StartingDoesNotReleaseTheHold()
    {
        var h = new Harness();
        h.Native.StatusName = "Launched";
        h.Core.EnsureStarted();
        h.Core.OnLifecycleEvent("Launched", null);
        Assert.Equal(0, h.Native.ReadyCalls);
        Assert.Equal(0, h.Channel.ReadyCalls);
    }

    [Fact]
    public void TheReleaseContractPublishesThenNotifiesOnceCalled()
    {
        var h = new Harness();
        h.Core.EnsureStarted();
        Assert.True(h.Core.ReleaseStartupHold());
        Assert.Equal(1, h.Native.ReadyCalls);
        Assert.True(h.Native.Order.IndexOf("publish") < h.Native.Order.IndexOf("ready"));
    }

    [Fact]
    public void AFailedPublishKeepsTheHoldAndReportsFalse()
    {
        var h = new Harness();
        h.Native.ThrowOnPublish = true;
        Assert.False(h.Core.ReleaseStartupHold());
        Assert.Equal(0, h.Native.ReadyCalls);
    }

    [Fact]
    public void AFailedNotifyReportsFalseAndCanBeRetried()
    {
        var h = new Harness();
        h.Native.ThrowOnReady = true;
        Assert.False(h.Core.ReleaseStartupHold());
        h.Native.ThrowOnReady = false;
        Assert.True(h.Core.ReleaseStartupHold());
        Assert.Equal(1, h.Native.ReadyCalls);
    }
}
