using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Lifecycle;
using Xunit;

namespace BugseePlugin.Tests.Channel;

public class ChannelHolderTests
{
    private static void Put(ChannelHolder h, string tag, SubmissionKind kind = SubmissionKind.Log)
        => h.Submit(kind, ch => ch.Log(null, tag, null, LogSource.Custom));

    [Fact]
    public void LatestChannelAlwaysReplacesTheOldOne()
    {
        var a = new FakeChannel();
        var b = new FakeChannel();
        var h = new ChannelHolder(scheduler: new InlineScheduler());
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
        var h = new ChannelHolder(scheduler: new InlineScheduler());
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
        var h = new ChannelHolder(scheduler: new InlineScheduler());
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
        var h = new ChannelHolder(scheduler: new InlineScheduler());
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
    public void BacklogIsNeverDrainedOnTheCallerOfSetStatusSubmitOrRegistrationDispose()
    {
        var sched = new ManualScheduler();
        var h = new ChannelHolder(scheduler: sched);
        var ch = new FakeChannel();
        h.OnChannelAvailable(ch);
        Put(h, "1"); Put(h, "2");
        h.SetStatus(SdkStatus.Launched);              // lifecycle thread: only asks for a drain
        Assert.Empty(ch.Calls);
        Assert.Equal(1, sched.Pending);
        Put(h, "3");                                  // backlog pending: queued, not sent inline
        using (h.EnterRegistration()) { }             // registration dispose: also only asks
        Assert.Empty(ch.Calls);
        Assert.Equal(1, sched.Pending);               // one drain job at a time
        var drainThread = -1;
        ch.OnCall = _ => drainThread = Environment.CurrentManagedThreadId;
        Blocking.Completes(OffThread.Run(() => sched.RunAll()));
        Assert.Equal(new[] { "log4:1", "log4:2", "log4:3" }, ch.Calls);
        Assert.NotEqual(Environment.CurrentManagedThreadId, drainThread);
    }

    [Fact]
    public void DrainJobSendsABoundedSliceThenReschedulesKeepingFifo()
    {
        var sched = new ManualScheduler();
        var h = new ChannelHolder(maxBufferedPerKind: 1000, scheduler: sched, sliceSize: 4);
        var ch = new FakeChannel();
        h.OnChannelAvailable(ch);
        for (var i = 0; i < 10; i++) Put(h, i.ToString());
        h.SetStatus(SdkStatus.Launched);
        Assert.True(sched.RunOne());
        Assert.Equal(4, ch.Calls.Count);
        Assert.Equal(1, sched.Pending);               // the rest was handed to a fresh job
        sched.RunAll();
        Assert.Equal(Enumerable.Range(0, 10).Select(i => "log4:" + i), ch.Calls);
        Assert.Equal(0, sched.Pending);
    }

    [Fact]
    public void SustainedProducerFloodNeverMakesOneJobUnbounded()
    {
        var sched = new ManualScheduler();
        var h = new ChannelHolder(scheduler: sched, sliceSize: 5);
        h.OnChannelAvailable(new FakeChannel());
        var sends = 0;
        var ch = new FakeChannel();
        ch.OnCall = _ => { if (++sends < 100) Put(h, "flood"); }; // every send is answered by a new submission
        h.OnChannelAvailable(ch);
        Put(h, "seed");
        h.SetStatus(SdkStatus.Launched);
        Assert.True(sched.RunOne());
        Assert.Equal(5, sends);                       // exactly one slice, although work remains
        Assert.Equal(1, sched.Pending);
        sched.RunAll();
        Assert.Equal(0, h.BufferedCount(SubmissionKind.Log));
        Assert.Equal(100, sends);
    }

    [Fact]
    public void ItemQueuedWhileASliceIsSendingIsNotLeftWithoutADrainer()
    {
        var sched = new ManualScheduler();
        var h = new ChannelHolder(scheduler: sched);
        Put(h, "first");
        var ch = new FakeChannel();
        var fired = false;
        ch.OnCall = _ => { if (!fired) { fired = true; Put(h, "late"); } }; // queued while a send is in flight
        h.OnChannelAvailable(ch);
        h.SetStatus(SdkStatus.Launched);
        sched.RunAll();
        Assert.Equal(new[] { "log4:first", "log4:late" }, ch.Calls);
        Assert.Equal(0, h.BufferedCount(SubmissionKind.Log));
    }

    [Fact]
    public void DrainWaitsWhileARegistrationIsOpenAndResumesOnDispose()
    {
        var sched = new ManualScheduler();
        var h = new ChannelHolder(scheduler: sched);
        var ch = new FakeChannel();
        h.OnChannelAvailable(ch);
        h.SetStatus(SdkStatus.Launched);
        var scope = h.EnterRegistration();
        Put(h, "x");
        sched.RunAll();                               // even a stray job must not send during registration
        Assert.Empty(ch.Calls);
        scope.Dispose();
        sched.RunAll();
        Assert.Equal(new[] { "log4:x" }, ch.Calls);
    }

    [Fact]
    public void ASchedulerThatThrowsDoesNotWedgeTheHolder()
    {
        var h = new ChannelHolder(scheduler: new ThrowingOnceScheduler());
        var ch = new FakeChannel();
        h.OnChannelAvailable(ch);
        Put(h, "a");
        h.SetStatus(SdkStatus.Launched);              // Post throws once: flag is reset
        h.Flush();                                    // next request works
        Assert.Equal(new[] { "log4:a" }, ch.Calls);
    }

    private sealed class ThrowingOnceScheduler : IBacklogScheduler
    {
        private bool _thrown;
        public void Post(Action work)
        {
            if (!_thrown) { _thrown = true; throw new InvalidOperationException(); }
            work();
        }
    }

    [Fact]
    public void OnChannelAvailableTakesNoLockSoNativeRegistrationCannotDeadlock()
    {
        var h = new ChannelHolder(scheduler: new InlineScheduler());
        using var release = new ManualResetEventSlim();
        using var inSend = new ManualResetEventSlim();
        // The send parks until the test releases it: no timeout, so it cannot leave the channel on its own.
        var blocker = new FakeChannel { OnCall = _ => { inSend.Set(); release.Wait(); } };
        h.OnChannelAvailable(blocker);
        h.SetStatus(SdkStatus.Launched);
        var t = OffThread.Run(() => Put(h, "slow"));
        try
        {
            Blocking.Signalled(inSend, "the slow send never reached the channel");
            // a send is in flight on another thread; the callback, reads, status and queries must all complete
            var other = new FakeChannel();
            Blocking.Completes(OffThread.Run(() => h.OnChannelAvailable(other)), "OnChannelAvailable blocked behind the in-flight send");
            Blocking.Completes(OffThread.Run(() => { _ = h.Current; _ = h.Status; _ = h.BufferedCount(SubmissionKind.Log); Put(h, "queued"); }),
                "a read or submit blocked behind the in-flight send");
            // the overlap is proven by the handshake, not by a clock: the slow send is still parked in the channel
            Assert.False(t.IsCompleted);
            Assert.Same(other, h.Current);
            Assert.Equal(new[] { "log4:queued" }, other.Calls);
        }
        finally
        {
            release.Set();
        }
        Blocking.Completes(t);
        Assert.Equal(new[] { "log4:slow" }, blocker.Calls);
    }

    [Fact]
    public void ASecondProducerIsSentInlineOnItsOwnThreadWhileAnotherSendIsBlocked()
    {
        var h = new ChannelHolder(scheduler: new InlineScheduler());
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
            if (!inSend.IsSet) { inSend.Set(); release.Wait(); }
        };
        h.OnChannelAvailable(blocker);
        h.SetStatus(SdkStatus.Launched);
        var a = OffThread.Run(() => Put(h, "A"));
        try
        {
            Blocking.Signalled(inSend, "A never reached the channel");
            int bThread = 0, sentOn = -1;
            var b = OffThread.Run(() =>
            {
                bThread = Environment.CurrentManagedThreadId;
                h.Submit(SubmissionKind.Log, c => { sentOn = Environment.CurrentManagedThreadId; c.Log(null, "B", null, LogSource.Custom); });
                Assert.Equal(bThread, sentOn); // reached the channel on B's thread before Submit returned
            });
            Blocking.Completes(b, "B blocked behind A's in-flight send");
            Assert.False(a.IsCompleted); // B finished while A was still parked in the channel
        }
        finally
        {
            release.Set();
        }
        Blocking.Completes(a);
    }

    [Fact]
    public void KeepWithStampBuffersBeforeLaunchAndFlushesInOrderOnLaunching()
    {
        var ch = new FakeChannel();
        var h = new ChannelHolder(scheduler: new InlineScheduler());
        h.OnChannelAvailable(ch);
        Put(h, "1"); Put(h, "2"); Put(h, "3");
        Assert.Empty(ch.Calls);
        Assert.Equal(3, h.BufferedCount(SubmissionKind.Log));
        h.SetStatus(SdkStatus.Launching);
        Assert.Equal(new[] { "log4:1", "log4:2", "log4:3" }, ch.Calls);
        Assert.Equal(0, h.DroppedCount(SubmissionKind.Log));
    }

    [Fact]
    public void ItemsProducedAfterStopAreKeptAndFlushedAsABurstAtTheNextLaunching()
    {
        var keepCh = new FakeChannel();
        var keep = new ChannelHolder(scheduler: new InlineScheduler());
        keep.OnChannelAvailable(keepCh);
        keep.SetStatus(SdkStatus.Launched);
        keep.SetStatus(SdkStatus.Stopping);
        Put(keep, "k");
        keep.SetStatus(SdkStatus.Stopped);
        Put(keep, "k2");
        Assert.Empty(keepCh.Calls);
        Assert.Equal(2, keep.BufferedCount(SubmissionKind.Log));
        keep.SetStatus(SdkStatus.Launching);
        Assert.Equal(new[] { "log4:k", "log4:k2" }, keepCh.Calls);
    }

    [Fact]
    public void IosHoldsNetworkEventsUntilLaunchedButNotLogsOrBreadcrumbs()
    {
        var ch = new FakeChannel(ChannelPlatformFacts.Ios);
        var h = new ChannelHolder(scheduler: new InlineScheduler());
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
        var h = new ChannelHolder(scheduler: new InlineScheduler());
        h.OnChannelAvailable(ch);
        h.SetStatus(SdkStatus.Launching);
        h.Submit(SubmissionKind.Network, c => c.AddNetworkEvent(T.Net("n1"), true));
        Assert.Contains("net:n1", ch.Calls);
    }

    [Fact]
    public void ASendThatThrowsDropsOnlyThatItemAndKeepsNoMessage()
    {
        var ch = new FakeChannel { ThrowOnLog = true };
        var h = new ChannelHolder(scheduler: new InlineScheduler());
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
        var h = new ChannelHolder(maxBufferedPerKind: 2, scheduler: new InlineScheduler());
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
        var h = new ChannelHolder(scheduler: new InlineScheduler());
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
        var h = new ChannelHolder(maxBufferedPerKind: 100000, scheduler: new InlineScheduler());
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
        var h = new ChannelHolder(scheduler: new InlineScheduler());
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
