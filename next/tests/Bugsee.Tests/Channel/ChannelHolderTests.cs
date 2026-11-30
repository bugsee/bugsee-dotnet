using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bugsee.Internal.Channel;
using Bugsee.Internal.Lifecycle;
using Xunit;

namespace Bugsee.Tests.Channel;

public class ChannelHolderTests
{
    private static void Put(ChannelHolder h, string tag, SubmissionKind kind = SubmissionKind.Log)
        => h.Submit(kind, ch => ch.Log(null, tag, null, LogSource.Custom));

    [Fact]
    public void LatestChannelAlwaysReplacesTheOldOne()
    {
        var a = new FakeChannel();
        var b = new FakeChannel();
        var h = new ChannelHolder();
        h.OnChannelAvailable(a);
        h.OnChannelAvailable(b);
        Assert.Same(b, h.Current);
        h.SetStatus(SdkStatus.Launched);
        Put(h, "x");
        Assert.Empty(a.Calls);
        Assert.Single(b.Calls);
    }

    [Fact]
    public void ItemsBufferedForTheOldChannelGoToTheNewOneAtSendTime()
    {
        var a = new FakeChannel();
        var b = new FakeChannel();
        var h = new ChannelHolder();
        h.OnChannelAvailable(a);
        Put(h, "early");               // not launched: kept
        h.OnChannelAvailable(b);       // identity refined: new channel
        h.OnLifecycle(LifecycleDispatcher.Classify(LifecycleEventNames.Prefix + "Launching", null));
        Assert.Empty(a.Calls);
        Assert.Equal(new[] { "log4:early" }, b.Calls);
    }

    [Fact]
    public void NothingIsSentFromInsideTheCallbackOnlyAfterSetWrapperReturns()
    {
        var ch = new FakeChannel();
        var h = new ChannelHolder();
        h.SetStatus(SdkStatus.Launched);
        Put(h, "buffered-before-channel"); // channel missing: buffered

        using (h.EnterRegistration())
        {
            // --- inside native setWrapper: the callback stores and returns ---
            h.OnChannelAvailable(ch);
            h.Flush();                      // even an explicit flush must not send now
            Put(h, "during");               // nor may a new submission
            Assert.Empty(ch.Calls);
        }

        Assert.Equal(new[] { "log4:buffered-before-channel", "log4:during" }, ch.Calls);
    }

    [Fact]
    public void NestedRegistrationsFlushOnlyWhenTheLastOneCloses()
    {
        var ch = new FakeChannel();
        var h = new ChannelHolder();
        h.SetStatus(SdkStatus.Launched);
        h.OnChannelAvailable(ch);
        var outer = h.EnterRegistration();
        var inner = h.EnterRegistration();
        Put(h, "a");
        inner.Dispose();
        Assert.Empty(ch.Calls);
        outer.Dispose();
        Assert.Single(ch.Calls);
        outer.Dispose(); // double dispose is harmless
        Assert.Single(ch.Calls);
    }

    [Fact]
    public void DrainerPassIsBoundedUnderASustainedProducerFlood()
    {
        var h = new ChannelHolder();
        for (var i = 0; i < 3; i++) Put(h, "b" + i);
        var sends = 0;
        var ch = new FakeChannel();
        ch.OnCall = _ =>
        {
            // a producer that outpaces the drain: every send is answered by a new submission
            if (Interlocked.Increment(ref sends) < 10000) Put(h, "flood");
        };
        h.OnChannelAvailable(ch);
        var drainer = Task.Run(() => h.SetStatus(SdkStatus.Launched));
        Assert.True(Blocking.Within(drainer, 5000), "the drainer must return");
        // Each pass is bounded, but the rest is handed to a new pass: eventually everything is delivered.
        var deadline = Environment.TickCount64 + 20000;
        while (h.BufferedCount(SubmissionKind.Log) > 0 && Environment.TickCount64 < deadline) Thread.Sleep(10);
        Assert.Equal(0, h.BufferedCount(SubmissionKind.Log));
        Assert.True(Volatile.Read(ref sends) >= 3);
    }

    [Fact]
    public void ItemQueuedWhileASendIsInFlightIsNotLeftStuckWhenTheDrainerExits()
    {
        var h = new ChannelHolder();
        Put(h, "first");
        var release = new ManualResetEventSlim();
        var inSend = new ManualResetEventSlim();
        var first = 0;
        var ch = new FakeChannel { OnCall = _ => { if (Interlocked.Increment(ref first) == 1) { inSend.Set(); release.Wait(5000); } } };
        h.OnChannelAvailable(ch);
        var a = Task.Run(() => h.SetStatus(SdkStatus.Launched));
        Assert.True(inSend.Wait(5000));
        Put(h, "late"); // queued: backlog in flight, drainer busy
        release.Set();
        Assert.True(Blocking.Within(a, 5000));
        var deadline = Environment.TickCount64 + 5000;
        while (h.BufferedCount(SubmissionKind.Log) > 0 && Environment.TickCount64 < deadline) Thread.Sleep(10);
        Assert.Equal(0, h.BufferedCount(SubmissionKind.Log));
        Assert.Contains("log4:late", ch.Calls);
    }

    [Fact]
    public void OnChannelAvailableTakesNoLockSoNativeRegistrationCannotDeadlock()
    {
        var h = new ChannelHolder();
        var release = new ManualResetEventSlim();
        var inSend = new ManualResetEventSlim();
        var blocker = new FakeChannel { OnCall = _ => { inSend.Set(); release.Wait(5000); } };
        h.OnChannelAvailable(blocker);
        h.SetStatus(SdkStatus.Launched);
        var t = Task.Run(() => Put(h, "slow"));
        Assert.True(inSend.Wait(5000));
        // a send is in flight on another thread; the callback, reads, status and queries must all complete
        var other = new FakeChannel();
        Assert.True(Blocking.Within(Task.Run(() => h.OnChannelAvailable(other)), 2000));
        Assert.True(Blocking.Within(Task.Run(() => { _ = h.Current; _ = h.Status; _ = h.BufferedCount(SubmissionKind.Log); Put(h, "queued"); }), 2000));
        release.Set();
        Assert.True(Blocking.Within(t, 5000));
    }

    [Fact]
    public void ASecondProducerIsSentInlineOnItsOwnThreadWhileAnotherSendIsBlocked()
    {
        var h = new ChannelHolder();
        var release = new ManualResetEventSlim();
        var inSend = new ManualResetEventSlim();
        var threads = new Dictionary<string, int>();
        var ch = new FakeChannel
        {
            OnCall = _ => { }
        };
        var blocker = new FakeChannel();
        blocker.OnCall = _ =>
        {
            if (!inSend.IsSet) { inSend.Set(); release.Wait(5000); }
        };
        h.OnChannelAvailable(blocker);
        h.SetStatus(SdkStatus.Launched);
        var a = Task.Run(() => Put(h, "A"));
        Assert.True(inSend.Wait(5000));
        int bThread = 0, sentOn = -1;
        var b = Task.Run(() =>
        {
            bThread = Environment.CurrentManagedThreadId;
            h.Submit(SubmissionKind.Log, c => { sentOn = Environment.CurrentManagedThreadId; c.Log(null, "B", null, LogSource.Custom); });
            Assert.Equal(bThread, sentOn); // reached the channel on B's thread before Submit returned
        });
        Assert.True(Blocking.Within(b, 2000));
        release.Set();
        Assert.True(Blocking.Within(a, 5000));
    }

    [Fact]
    public void KeepWithStampBuffersBeforeLaunchAndFlushesInOrderOnLaunching()
    {
        var ch = new FakeChannel();
        var h = new ChannelHolder(PreLaunchPolicy.KeepWithStamp);
        h.OnChannelAvailable(ch);
        Put(h, "1"); Put(h, "2"); Put(h, "3");
        Assert.Empty(ch.Calls);
        Assert.Equal(3, h.BufferedCount(SubmissionKind.Log));
        h.SetStatus(SdkStatus.Launching);
        Assert.Equal(new[] { "log4:1", "log4:2", "log4:3" }, ch.Calls);
        Assert.Equal(0, h.DroppedCount(SubmissionKind.Log));
    }

    [Fact]
    public void DropPolicyDiscardsBeforeLaunchAndWhatWasQueued()
    {
        var ch = new FakeChannel();
        var h = new ChannelHolder(PreLaunchPolicy.Drop);
        h.OnChannelAvailable(ch);
        Put(h, "before");                    // dropped immediately
        Assert.Equal(1, h.DroppedCount(SubmissionKind.Log));
        h.SetStatus(SdkStatus.Launching);
        Put(h, "after");                     // produced after Launching: kept
        Assert.Equal(new[] { "log4:after" }, ch.Calls);
    }

    [Fact]
    public void DropPolicyDiscardsAnAlreadyQueuedItemWhenLaunchingArrives()
    {
        var h = new ChannelHolder(PreLaunchPolicy.Drop);
        h.SetStatus(SdkStatus.Launching);    // status says running, but no channel yet: items wait
        Put(h, "waiting");
        Assert.Equal(1, h.BufferedCount(SubmissionKind.Log));
        h.SetStatus(SdkStatus.Stopped);
        h.SetStatus(SdkStatus.Launching);    // relaunch: the choice applies again, queue is discarded first
        Assert.Equal(0, h.BufferedCount(SubmissionKind.Log));
        Assert.Equal(1, h.DroppedCount(SubmissionKind.Log));
    }

    [Fact]
    public void AfterStopItemsAreBufferedOrDroppedPerPolicy()
    {
        var keepCh = new FakeChannel();
        var keep = new ChannelHolder(PreLaunchPolicy.KeepWithStamp);
        keep.OnChannelAvailable(keepCh);
        keep.SetStatus(SdkStatus.Launched);
        keep.SetStatus(SdkStatus.Stopping);
        Put(keep, "k");
        keep.SetStatus(SdkStatus.Stopped);
        Assert.Empty(keepCh.Calls);
        keep.SetStatus(SdkStatus.Launching);
        Assert.Single(keepCh.Calls);

        var drop = new ChannelHolder(PreLaunchPolicy.Drop);
        drop.SetStatus(SdkStatus.Stopped);
        Put(drop, "d");
        Assert.Equal(1, drop.DroppedCount(SubmissionKind.Log));
        Assert.Equal(0, drop.BufferedCount(SubmissionKind.Log));
    }

    [Fact]
    public void IosHoldsNetworkEventsUntilLaunchedButNotLogsOrBreadcrumbs()
    {
        var ch = new FakeChannel(ChannelPlatformFacts.Ios);
        var h = new ChannelHolder();
        h.OnChannelAvailable(ch);
        h.SetStatus(SdkStatus.Launching);
        h.Submit(SubmissionKind.Network, c => c.AddNetworkEvent(T.Net("n1"), true));
        h.Submit(SubmissionKind.Breadcrumb, c => c.AddBreadcrumb(T.Crumb("b1"), true));
        Put(h, "l1");
        Assert.Equal(new[] { "log4:l1", "crumb:b1" }.OrderBy(x => x), ch.Calls.OrderBy(x => x));
        Assert.Equal(1, h.BufferedCount(SubmissionKind.Network));
        h.SetStatus(SdkStatus.Launched);
        Assert.Contains("net:n1", ch.Calls);
        Assert.Equal(0, h.BufferedCount(SubmissionKind.Network));
    }

    [Fact]
    public void AndroidSendsNetworkEventsAlreadyWhileLaunching()
    {
        var ch = new FakeChannel(ChannelPlatformFacts.Android);
        var h = new ChannelHolder();
        h.OnChannelAvailable(ch);
        h.SetStatus(SdkStatus.Launching);
        h.Submit(SubmissionKind.Network, c => c.AddNetworkEvent(T.Net("n1"), true));
        Assert.Contains("net:n1", ch.Calls);
    }

    [Fact]
    public void ASendThatThrowsDropsOnlyThatItemAndKeepsNoMessage()
    {
        var ch = new FakeChannel { ThrowOnLog = true };
        var h = new ChannelHolder();
        h.OnChannelAvailable(ch);
        h.SetStatus(SdkStatus.Launched);
        Put(h, "boom");
        ch.ThrowOnLog = false;
        Put(h, "ok");
        Assert.Equal(1, h.SendFailureCount);
        Assert.Equal(new[] { "log4:ok" }, ch.Calls);
    }

    [Fact]
    public void QueueOverflowDropsTheOldest()
    {
        var ch = new FakeChannel();
        var h = new ChannelHolder(maxBufferedPerKind: 2);
        h.OnChannelAvailable(ch);
        Put(h, "1"); Put(h, "2"); Put(h, "3");
        Assert.Equal(1, h.DroppedCount(SubmissionKind.Log));
        h.SetStatus(SdkStatus.Launching);
        Assert.Equal(new[] { "log4:2", "log4:3" }, ch.Calls);
    }

    [Fact]
    public void ClearedWrapperKeepsItemsAndSendsThemToTheNextChannel()
    {
        var a = new FakeChannel();
        var h = new ChannelHolder();
        h.OnChannelAvailable(a);
        h.SetStatus(SdkStatus.Launched);
        h.OnWrapperCleared();
        Put(h, "x");
        Assert.Empty(a.Calls);
        var b = new FakeChannel();
        using (h.EnterRegistration()) h.OnChannelAvailable(b);
        Assert.Single(b.Calls);
    }

    [Fact]
    public void ConcurrentProducersDeliverEverythingOnceInProducerOrder()
    {
        var ch = new FakeChannel();
        var h = new ChannelHolder(maxBufferedPerKind: 100000);
        h.OnChannelAvailable(ch);
        h.SetStatus(SdkStatus.Launched);
        const int threads = 4, per = 500;
        Parallel.For(0, threads, t =>
        {
            for (var i = 0; i < per; i++) Put(h, $"{t}:{i}");
        });
        Assert.Equal(threads * per, ch.Calls.Count);
        Assert.Equal(ch.Calls.Count, ch.Calls.Distinct().Count());
        for (var t = 0; t < threads; t++)
        {
            var mine = ch.Calls.Where(c => c.StartsWith($"log4:{t}:")).Select(c => int.Parse(c.Substring(c.LastIndexOf(':') + 1))).ToList();
            Assert.Equal(Enumerable.Range(0, per), mine);
        }
    }

    [Fact]
    public void OnLifecycleIgnoresEventsThatAreNotTransitions()
    {
        var h = new ChannelHolder();
        h.OnLifecycle(LifecycleDispatcher.Classify(LifecycleEventNames.Prefix + "Launched", null));
        Assert.Equal(SdkStatus.Launched, h.Status);
        h.OnLifecycle(LifecycleDispatcher.Classify(LifecycleEventNames.Prefix + "RelaunchedAfterCrash", null));
        h.OnLifecycle(LifecycleDispatcher.Classify(LifecycleEventNames.Prefix + "BlackoutStarted", null));
        Assert.Equal(SdkStatus.Launched, h.Status);
    }

    [Fact]
    public void PlatformFactsAreRecorded()
    {
        Assert.True(ChannelPlatformFacts.Ios.HoldsNetworkUntilLaunched);
        Assert.True(ChannelPlatformFacts.Ios.NativeNetworkFactoryReturnsNull);
        Assert.False(ChannelPlatformFacts.Android.HoldsNetworkUntilLaunched);
        Assert.False(ChannelPlatformFacts.Android.NativeNetworkFactoryReturnsNull);
    }
}
