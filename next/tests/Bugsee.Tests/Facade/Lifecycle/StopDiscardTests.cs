using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Internal.Safety;
using BugseePlugin.Tests.Channel;
using BugseePlugin.Tests.Facade.Capture;
using BugseePlugin.Tests.Facade.Core;
using BugseePlugin.Tests.Facade.Data;
using BugseePlugin.Tests.Facade.Exceptions;
using BugseePlugin.Tests.Facade.Performance;
using BugseePlugin.Tests.Facade.Reports;
using Xunit;

namespace BugseePlugin.Tests.Facade.LifecycleArea;

/// <summary>
/// Product decision (R2): what the app produces AFTER a user-initiated Stop is discarded, never queued for a later launch.
/// What was produced BEFORE the first launch is still kept and stamped. See docs/facade/p2-lifecycle.md, "Stop discards".
/// </summary>
public class StopDiscardTests
{
    private sealed class Stack : IDisposable
    {
        private readonly IDisposable _scope;

        public Stack(bool holderLaunched = true)
        {
            Native = new FakeNativeLifecycle { EventsOnLaunch = new[] { LifecycleEventNames.Launching, LifecycleEventNames.Launched } };
            Data = new FakeData();
            Capture = new FakeNativeCapture(launched: holderLaunched);
            Exceptions = new FakeNativeExceptions();
            Reports = new FakeNativeReports();
            Perf = new FakePerformance();
            Runtime = new FacadeRuntime(new FakeNativeCore(NativePlatform.Android))
                .UseLifecycle(Native, new ManualTime())
                .UseData(Data)
                .UseCapture(Capture)
                .UseExceptions(Exceptions)
                .UseReports(Reports)
                .UsePerformance(Perf);
            _ = Runtime.CaptureEngine; // production creates it before any submit; it connects the holder to the stop window
            _scope = FacadeRuntime.Override(Runtime);
        }

        public FacadeRuntime Runtime { get; }
        public FakeNativeLifecycle Native { get; }
        public FakeData Data { get; }
        public FakeNativeCapture Capture { get; }
        public FakeNativeExceptions Exceptions { get; }
        public FakeNativeReports Reports { get; }
        public FakePerformance Perf { get; }
        public ChannelHolder Holder => Capture.Holder;
        public FakeChannel Channel => Capture.Channel_;

        public Task<LaunchResult> LaunchAsync() => Runtime.LifecycleController.LaunchAsync("TOKEN", null);

        /// <summary>User stop, then the native "Stopped" event the holder is fed by in production.</summary>
        public async Task StopAsync()
        {
            await Runtime.LifecycleController.StopAsync();
            Holder.SetStatus(SdkStatus.Stopped);
        }

        public void Dispose() => _scope.Dispose();
    }

    // ---- logs, network, breadcrumbs (the ChannelHolder queue) ----

    [Fact]
    public async Task ALogAfterStopIsDiscardedNotQueued()
    {
        using var s = new Stack();
        await s.LaunchAsync();
        await s.StopAsync();
        Assert.False(Bugsee.AddLogEntry("t", "after stop"));
        Assert.Equal(0, s.Holder.BufferedCount(SubmissionKind.Log));
        s.Holder.SetStatus(SdkStatus.Launched);
        Assert.Empty(s.Channel.Logs5);
        Assert.Empty(s.Channel.Logs4);
    }

    [Fact]
    public async Task ANetworkEventAfterStopIsDiscardedNotQueued()
    {
        using var s = new Stack();
        await s.LaunchAsync();
        await s.StopAsync();
        Assert.False(Bugsee.AddNetworkEvent(new BugseeNetworkEventInfo("e1") { Method = "GET", Url = "https://x.invalid/" }));
        Assert.Equal(0, s.Holder.BufferedCount(SubmissionKind.Network));
        s.Holder.SetStatus(SdkStatus.Launched);
        Assert.Empty(s.Channel.Network);
    }

    [Fact]
    public async Task ACaptureBreadcrumbAfterStopIsDiscardedNotQueued()
    {
        using var s = new Stack();
        await s.LaunchAsync();
        await s.StopAsync();
        Assert.False(s.Runtime.CaptureEngine.AddBreadcrumb(new BreadcrumbRecord("c", "manual", "m", "info", null, 0)));
        Assert.Equal(0, s.Holder.BufferedCount(SubmissionKind.Breadcrumb));
        s.Holder.SetStatus(SdkStatus.Launched);
        Assert.Empty(s.Channel.Crumbs);
    }

    [Fact]
    public async Task ATraceLogAndAnHttpEventAfterStopAreDiscardedNotQueued()
    {
        using var s = new Stack();
        await s.LaunchAsync();
        await s.StopAsync();
        Assert.False(s.Runtime.CaptureEngine.AddTraceLog(null, "trace line", null));
        Assert.False(s.Runtime.CaptureEngine.AddHttpEvent(new NetworkEventRecord("h1", "GET", "https://x.invalid/", "Before", 0, null, null, null, 0)));
        Assert.Equal(0, s.Holder.BufferedCount(SubmissionKind.Log));
        Assert.Equal(0, s.Holder.BufferedCount(SubmissionKind.Network));
    }

    // ---- the direct-to-native data paths ----

    [Fact]
    public async Task EveryRecordingDataCallAfterStopNeverReachesNative()
    {
        using var s = new Stack();
        await s.LaunchAsync();
        await s.StopAsync();
        s.Data.Calls.Clear();

        Assert.False(Bugsee.Event("purchase"));
        Bugsee.Trace("k", 1);
        Bugsee.Log("hello");
        Assert.False(Bugsee.AddBreadcrumb(new BugseeBreadcrumb("tapped", "ui", BreadcrumbLevel.Info, null)));
        Assert.False(Bugsee.Notify("title"));
        Assert.False(Bugsee.SetAttribute("a", "b"));
        Bugsee.SetUserIdentifier("someone");

        Assert.Empty(s.Data.Calls);
    }

    [Fact]
    public async Task SpansAfterStopAreInertAndNeverReachNative()
    {
        using var s = new Stack();
        await s.LaunchAsync();
        await s.StopAsync();
        s.Perf.Calls.Clear();
        var tx = Bugsee.StartTransaction("checkout", "ui.load");
        var span = Bugsee.StartSpan("db", "q");
        Assert.True(tx.IsFinished);
        Assert.True(span.IsFinished);
        Assert.Empty(s.Perf.Calls);
    }

    [Fact]
    public async Task ExceptionsAfterStopAreDiscardedEvenWhileNativeStillSaysRunning()
    {
        using var s = new Stack();
        await s.LaunchAsync();
        await s.StopAsync();
        s.Exceptions.Running = true; // native lags: it still reports IsLaunched
        Assert.False(await Bugsee.LogException(new InvalidOperationException("x")));
        Assert.False(await Bugsee.LogUnhandledException(new InvalidOperationException("x")));
        Bugsee.Assert(false, "d", "l");
        Assert.Empty(s.Exceptions.Calls);
    }

    [Fact]
    public async Task ReportsAfterStopAreDiscardedEvenWhileNativeStillSaysRunning()
    {
        using var s = new Stack();
        await s.LaunchAsync();
        await s.StopAsync();
        s.Reports.Running = true;
        Bugsee.Upload("t");
        Bugsee.ShowReport("t");
        IBugseeExtendedReport? created = null;
        var called = false;
        Bugsee.CreateReport(r => { called = true; created = r; });
        Assert.Empty(s.Reports.Uploaded);
        Assert.Empty(s.Reports.Shown);
        Assert.Equal(0, s.Reports.Creates);
        Assert.True(called);
        Assert.Null(created);
    }

    // ---- what is NOT discarded ----

    [Fact]
    public async Task ClearsAndReadsStillReachNativeAfterStop()
    {
        using var s = new Stack();
        await s.LaunchAsync();
        Assert.True(Bugsee.SetAttribute("a", "b"));
        await s.StopAsync();
        s.Data.Calls.Clear();
        Bugsee.ClearAttribute("a");
        Bugsee.ClearAllAttributes();
        Bugsee.ClearUserIdentifier();
        Bugsee.GetAttribute("a");
        Bugsee.GetUserIdentifier();
        Assert.NotEmpty(s.Data.Calls);
        Assert.Contains(s.Data.Calls, c => c.Contains("Clear", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task SetUserIdentifierWithNullOrEmptyIsAClearAndReachesNativeAfterStop(string? clear)
    {
        using var s = new Stack();
        await s.LaunchAsync();
        Bugsee.SetUserIdentifier("alice");
        await s.StopAsync();
        s.Data.Calls.Clear();
        Bugsee.SetUserIdentifier(clear);
        Assert.Contains(nameof(FakeData.SetUserIdentifier), s.Data.Calls);
        Assert.Null(s.Data.UserIdentifier);
    }

    [Fact]
    public async Task SetUserIdentifierWithAValueIsStillDiscardedAfterStop()
    {
        using var s = new Stack();
        await s.LaunchAsync();
        Bugsee.SetUserIdentifier("alice");
        await s.StopAsync();
        s.Data.Calls.Clear();
        Bugsee.SetUserIdentifier("bob");
        Assert.Empty(s.Data.Calls);
        Assert.Equal("alice", s.Data.UserIdentifier);
    }

    [Fact]
    public async Task ItemsProducedBeforeTheFirstLaunchAreStillKept()
    {
        using var s = new Stack(holderLaunched: false);
        Assert.True(Bugsee.AddLogEntry("t", "early"));
        Assert.Equal(1, s.Holder.BufferedCount(SubmissionKind.Log));
        await s.Runtime.LifecycleController.StopAsync(); // nothing runs: not a user stop
        Assert.True(Bugsee.AddLogEntry("t", "early 2"));
        Assert.Equal(2, s.Holder.BufferedCount(SubmissionKind.Log));
        await s.LaunchAsync();
        s.Holder.SetStatus(SdkStatus.Launched);
        Assert.Equal(2, s.Channel.Logs5.Count);
    }

    [Fact]
    public async Task ANativeOriginatedStopWithoutAUserStopStillQueues()
    {
        using var s = new Stack();
        await s.LaunchAsync();
        s.Native.Emit("Stopped");
        s.Holder.SetStatus(SdkStatus.Stopped);
        Assert.True(Bugsee.AddLogEntry("t", "queued"));
        Assert.Equal(1, s.Holder.BufferedCount(SubmissionKind.Log));
    }

    // ---- what was queued BEFORE the stop, and a later launch ----

    [Fact]
    public async Task ItemsStillQueuedWhenTheUserStopsAreDroppedNotFlushedIntoTheNextLaunch()
    {
        using var s = new Stack(holderLaunched: false);
        Assert.True(Bugsee.AddLogEntry("t", "queued early"));
        await s.LaunchAsync(); // holder not told Launched yet: the line is still queued
        Assert.Equal(1, s.Holder.BufferedCount(SubmissionKind.Log));
        await s.StopAsync();
        Assert.Equal(0, s.Holder.BufferedCount(SubmissionKind.Log));
        s.Holder.SetStatus(SdkStatus.Launched);
        Assert.Empty(s.Channel.Logs5);
    }

    [Fact]
    public async Task ARelaunchStartsCleanAndRecordsAgain()
    {
        using var s = new Stack();
        await s.LaunchAsync();
        await s.StopAsync();
        Assert.False(Bugsee.AddLogEntry("t", "while stopped"));
        s.Native.EventsOnLaunch = new[] { LifecycleEventNames.Launching, LifecycleEventNames.Launched };
        Assert.Equal(LaunchResult.Launched, await s.LaunchAsync());
        s.Holder.SetStatus(SdkStatus.Launched);
        Assert.True(Bugsee.AddLogEntry("t", "after relaunch"));
        Assert.True(Bugsee.Event("e"));
        Assert.Equal(new[] { "after relaunch" }, s.Channel.Logs5.Select(l => l.Text).ToArray());
    }

    [Fact]
    public async Task RelaunchAsyncDiscardsWhatIsProducedBetweenItsStopAndItsLaunch()
    {
        using var s = new Stack();
        await s.LaunchAsync();
        s.Native.OnLaunchCalled = null;
        s.Native.StopCompletes = false;
        var relaunch = s.Runtime.LifecycleController.RelaunchAsync(null);
        s.Holder.SetStatus(SdkStatus.Stopped);
        Assert.False(Bugsee.AddLogEntry("t", "in the gap"));
        s.Native.PendingStopped!();
        await relaunch;
        s.Holder.SetStatus(SdkStatus.Launched);
        Assert.Empty(s.Channel.Logs5);
    }

    [Fact]
    public async Task AStopThatFailsNativelyStillDiscards()
    {
        using var s = new Stack();
        await s.LaunchAsync();
        s.Native.ThrowOnStop = true;
        await s.StopAsync();
        Assert.False(Bugsee.AddLogEntry("t", "x"));
        Assert.False(Bugsee.Event("e"));
    }

    [Fact]
    public async Task ARefusedRelaunchKeepsDiscarding()
    {
        using var s = new Stack();
        await s.LaunchAsync();
        await s.StopAsync();
        s.Native.Launch = LaunchMode.Refuse;
        s.Native.EventsOnLaunch = Array.Empty<string>();
        Assert.Equal(LaunchResult.Refused, await s.LaunchAsync());
        Assert.False(Bugsee.AddLogEntry("t", "x"));
        Assert.False(Bugsee.Event("e"));
    }

    // ---- races ----

    [Fact]
    public async Task AProducerRacingAStopNeverLeavesAnythingQueued()
    {
        for (var round = 0; round < 50; round++)
        {
            using var s = new Stack();
            await s.LaunchAsync();
            using var barrier = new Barrier(2);
            var stopped = 0;
            var producer = Task.Run(() =>
            {
                barrier.SignalAndWait();
                while (Volatile.Read(ref stopped) == 0)
                {
                    s.Holder.Submit(SubmissionKind.Log, c => c.Log("t", "x", null, LogSource.Custom));
                }
                for (var i = 0; i < 50; i++)
                {
                    s.Holder.Submit(SubmissionKind.Log, c => c.Log("t", "late", null, LogSource.Custom));
                }
            });
            var stopper = Task.Run(async () =>
            {
                barrier.SignalAndWait();
                await s.StopAsync();
                Volatile.Write(ref stopped, 1);
            });
            await Task.WhenAll(producer, stopper);
            Assert.Equal(0, s.Holder.BufferedCount(SubmissionKind.Log));
            s.Holder.SetStatus(SdkStatus.Launched);
            Assert.DoesNotContain(s.Channel.Logs5, l => l.Text == "late");
        }
    }

    [Fact]
    public async Task TheGateOpeningRacesSubmitsWithoutLeavingAnythingQueued()
    {
        for (var round = 0; round < 200; round++)
        {
            var gate = new ProductionGate();
            var holder = new ChannelHolder(scheduler: new ManualScheduler()); // no channel: everything queues
            holder.AttachProductionGate(gate);
            using var barrier = new Barrier(3);
            var producers = new[] { 0, 1 }.Select(_ => Task.Run(() =>
            {
                barrier.SignalAndWait();
                for (var i = 0; i < 100; i++) holder.Submit(SubmissionKind.Log, c => { });
            })).ToArray();
            var opener = Task.Run(() => { barrier.SignalAndWait(); gate.Begin(); });
            await Task.WhenAll(producers.Append(opener));
            Assert.Equal(0, holder.BufferedCount(SubmissionKind.Log));
            Assert.Equal(200, holder.DiscardedAfterStopCount(SubmissionKind.Log));
        }
    }
}
