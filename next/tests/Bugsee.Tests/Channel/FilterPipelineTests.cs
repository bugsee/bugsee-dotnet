using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Channel;
using Xunit;

namespace BugseePlugin.Tests.Channel;

public class FilterPipelineTests
{
    private sealed class Item { public string Text = ""; }

    private static (FilterPipeline<Item> P, ManualTime Time, List<FilterOutcome> Outcomes, List<Item> Delivered) Make(int maxPending = 256)
    {
        var time = new ManualTime();
        var outcomes = new List<FilterOutcome>();
        var p = new FilterPipeline<Item>(time, o => { lock (outcomes) outcomes.Add(o); }, maxPending);
        return (p, time, outcomes, new List<Item>());
    }

    [Fact]
    public void SynchronousKeepDelivers()
    {
        var (p, _, o, d) = Make();
        var item = new Item { Text = "a" };
        p.Run(item, ManagedFilters.FromSync<Item>(i => i), d.Add, TimeSpan.FromSeconds(9));
        Assert.Same(item, Assert.Single(d));
        Assert.Equal(new[] { FilterOutcome.Delivered }, o);
        Assert.Equal(0, p.PendingCount);
    }

    [Fact]
    public void FilterMayReplaceTheItem()
    {
        var (p, _, _, d) = Make();
        p.Run(new Item { Text = "secret" }, ManagedFilters.FromSync<Item>(i => new Item { Text = "x" }), d.Add, TimeSpan.FromSeconds(9));
        Assert.Equal("x", d.Single().Text);
    }

    [Fact]
    public void NullDecisionDrops()
    {
        var (p, _, o, d) = Make();
        p.Run(new Item(), ManagedFilters.FromSync<Item>(_ => null), d.Add, TimeSpan.FromSeconds(9));
        Assert.Empty(d);
        Assert.Equal(new[] { FilterOutcome.DroppedByFilter }, o);
    }

    [Fact]
    public void ThrowingFilterDropsAndNeverPassesTheOriginal()
    {
        var (p, _, o, d) = Make();
        p.Run(new Item(), (i, dec) => throw new InvalidOperationException("secret"), d.Add, TimeSpan.FromSeconds(9));
        Assert.Empty(d);
        Assert.Equal(new[] { FilterOutcome.DroppedFilterThrew }, o);
        Assert.Equal(0, p.PendingCount);
    }

    [Fact]
    public void FilterThatNeverAnswersDropsAtTheDeadline()
    {
        var (p, time, o, d) = Make();
        p.Run(new Item(), (i, dec) => { }, d.Add, TimeSpan.FromSeconds(9));
        Assert.Equal(1, p.PendingCount);
        time.Advance(TimeSpan.FromSeconds(8.9));
        Assert.Empty(o);
        time.Advance(TimeSpan.FromSeconds(0.2));
        Assert.Equal(new[] { FilterOutcome.DroppedDeadline }, o);
        Assert.Empty(d);
        Assert.Equal(0, p.PendingCount);
    }

    [Fact]
    public void LateReplyAfterTheDeadlineIsIgnoredAndWritesNothing()
    {
        var (p, time, o, d) = Make();
        Action<Item?>? decide = null;
        var item = new Item();
        p.Run(item, (i, dec) => decide = dec, d.Add, TimeSpan.FromSeconds(9));
        time.Advance(TimeSpan.FromSeconds(9));
        decide!(item);
        Assert.Empty(d);
        Assert.Equal(new[] { FilterOutcome.DroppedDeadline, FilterOutcome.LateReplyIgnored }, o);
    }

    [Fact]
    public void OnlyTheFirstDecisionCounts()
    {
        var (p, _, o, d) = Make();
        var item = new Item();
        p.Run(item, (i, dec) => { dec(i); dec(null); dec(i); }, d.Add, TimeSpan.FromSeconds(9));
        Assert.Single(d);
        Assert.Equal(new[] { FilterOutcome.Delivered, FilterOutcome.LateReplyIgnored, FilterOutcome.LateReplyIgnored }, o);
    }

    [Fact]
    public void ReplyBeforeTheDeadlineCancelsTheTimer()
    {
        var (p, time, o, d) = Make();
        Action<Item?>? decide = null;
        var item = new Item();
        p.Run(item, (i, dec) => decide = dec, d.Add, TimeSpan.FromSeconds(9));
        time.Advance(TimeSpan.FromSeconds(5));
        decide!(item);
        Assert.Equal(0, time.ScheduledCount);
        time.Advance(TimeSpan.FromSeconds(60));
        Assert.Equal(new[] { FilterOutcome.Delivered }, o);
    }

    [Fact]
    public void DoesNotBlockTheCallingThreadWaitingForADecision()
    {
        var (p, _, _, d) = Make();
        Action<Item?>? decide = null;
        var item = new Item();
        var returned = OffThread.Run(() => p.Run(item, (i, dec) => decide = dec, d.Add, TimeSpan.FromSeconds(9)));
        Blocking.Completes(returned, "Run waited for the decision"); // the decision is only made below, after Run returned
        Assert.Empty(d);
        Blocking.Completes(OffThread.Run(() => decide!(item)));
        Assert.Single(d);
    }

    [Fact]
    public void NoLockIsHeldWhileTheFilterRuns()
    {
        // The filter calls back into the pipeline from ANOTHER thread and waits for it: with a lock held that deadlocks.
        var (p, _, _, d) = Make();
        var innerDone = false;
        p.Run(new Item(), (i, dec) =>
        {
            Blocking.Completes(OffThread.Run(() =>
            {
                p.Run(new Item(), ManagedFilters.FromSync<Item>(x => x), d.Add, TimeSpan.FromSeconds(9));
                _ = p.PendingCount;
                innerDone = true;
            }), "the pipeline held a lock while the filter ran");
            dec(i);
        }, d.Add, TimeSpan.FromSeconds(9));
        Assert.True(innerDone);
        Assert.Equal(2, d.Count);
    }

    [Fact]
    public void ThrowingDeliverIsGuarded()
    {
        var (p, _, o, _) = Make();
        p.Run(new Item(), ManagedFilters.FromSync<Item>(i => i), _ => throw new InvalidOperationException(), TimeSpan.FromSeconds(9));
        Assert.Equal(new[] { FilterOutcome.DroppedDeliverThrew }, o);
    }

    [Fact]
    public void OverCapacityDropsNewItemsFailClosed()
    {
        var (p, _, o, d) = Make(maxPending: 2);
        for (var i = 0; i < 3; i++) p.Run(new Item(), (x, dec) => { }, d.Add, TimeSpan.FromSeconds(9));
        Assert.Equal(2, p.PendingCount);
        Assert.Equal(new[] { FilterOutcome.DroppedOverCapacity }, o);
    }

    [Fact]
    public void NoDeadlineItemsAreAbandonedEventuallySoMemoryIsBounded()
    {
        var time = new ManualTime();
        var o = new List<FilterOutcome>();
        var p = new FilterPipeline<Item>(time, o.Add, abandonAfter: TimeSpan.FromMinutes(5));
        var d = new List<Item>();
        Action<Item?>? decide = null;
        var item = new Item();
        p.Run(item, (i, dec) => decide = dec, d.Add, null);
        time.Advance(TimeSpan.FromMinutes(4));
        Assert.Equal(1, p.PendingCount);
        time.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(0, p.PendingCount);
        decide!(item);
        Assert.Empty(d);
    }

    [Fact]
    public async Task TaskFilterDecidesFromTheContinuation()
    {
        var (p, _, _, d) = Make();
        var tcs = new TaskCompletionSource<Item?>();
        p.Run(new Item(), ManagedFilters.FromTask<Item>(i => tcs.Task), d.Add, TimeSpan.FromSeconds(9));
        Assert.Empty(d);
        tcs.SetResult(new Item { Text = "ok" });
        await Task.Delay(50);
        Assert.Equal("ok", d.Single().Text);
    }

    [Fact]
    public async Task FaultedOrCanceledTaskFilterDrops()
    {
        var (p, _, o, d) = Make();
        p.Run(new Item(), ManagedFilters.FromTask<Item>(i => Task.FromException<Item?>(new InvalidOperationException())), d.Add, TimeSpan.FromSeconds(9));
        p.Run(new Item(), ManagedFilters.FromTask<Item>(i => Task.FromCanceled<Item?>(new CancellationToken(true))), d.Add, TimeSpan.FromSeconds(9));
        await Task.Delay(50);
        Assert.Empty(d);
        Assert.Equal(2, o.Count(x => x == FilterOutcome.DroppedByFilter));
    }

    private static async Task<List<string>> RunUnobserved(Func<Task> body)
    {
        var seen = new List<string>();
        EventHandler<UnobservedTaskExceptionEventArgs> h = (_, e) => { lock (seen) seen.Add(e.Exception.ToString()); };
        TaskScheduler.UnobservedTaskException += h;
        try
        {
            await body();
            for (var i = 0; i < 3; i++)
            {
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                await Task.Delay(20);
            }
        }
        finally { TaskScheduler.UnobservedTaskException -= h; }
        lock (seen) return seen.ToList();
    }

    [Fact]
    public async Task FaultingAsyncFilterIsObservedAndLeaksNothingToUnobservedTaskException()
    {
        var seen = await RunUnobserved(async () =>
        {
            var (p, t, o, d) = Make();
            p.Run(new Item(), ManagedFilters.FromTask<Item>(async i => { await Task.Yield(); throw new InvalidOperationException("user-secret-xyz"); }), d.Add, TimeSpan.FromSeconds(9));
            // and one that faults only after its deadline fired
            var tcs = new TaskCompletionSource<Item?>();
            p.Run(new Item(), ManagedFilters.FromTask<Item>(i => tcs.Task), d.Add, TimeSpan.FromSeconds(9));
            t.Advance(TimeSpan.FromSeconds(11));
            tcs.SetException(new InvalidOperationException("user-secret-xyz"));
            await Task.Delay(100);
            Assert.Empty(d);
        });
        Assert.DoesNotContain(seen, x => x.Contains("user-secret-xyz"));
        Assert.Empty(seen);
    }

    [Fact]
    public async Task NullTaskFromFilterDrops()
    {
        var (p, _, o, d) = Make();
        p.Run(new Item(), ManagedFilters.FromTask<Item>(i => null!), d.Add, TimeSpan.FromSeconds(9));
        await Task.Delay(20);
        Assert.Empty(d);
        Assert.Contains(FilterOutcome.DroppedByFilter, o);
    }

    [Fact]
    public void ThrowingObserverCannotBreakSubmission()
    {
        var p = new FilterPipeline<Item>(new ManualTime(), _ => throw new InvalidOperationException());
        var d = new List<Item>();
        p.Run(new Item(), ManagedFilters.FromSync<Item>(i => i), d.Add, TimeSpan.FromSeconds(9));
        Assert.Single(d);
    }
}

public class FilterDeadlinePolicyTests
{
    [Fact]
    public void OurDeadlineIsStrictlyEarlierThanTheSdkTen()
    {
        Assert.Equal(TimeSpan.FromSeconds(10), FilterDeadlinePolicy.SdkDeadline);
        Assert.Equal(TimeSpan.FromSeconds(9), FilterDeadlinePolicy.DefaultDeadline);
        Assert.True(FilterDeadlinePolicy.DefaultDeadline < FilterDeadlinePolicy.SdkDeadline);
    }

    [Theory]
    [InlineData("Log", "Android", 9)]
    [InlineData("Network", "Android", 9)]
    [InlineData("Breadcrumb", "Android", -1)] // no timer: pool not recycled, late reply still writes
    [InlineData("Log", "Ios", 9)]
    [InlineData("Network", "Ios", 9)]
    [InlineData("Breadcrumb", "Ios", 9)]  // iOS 7.1.0 now drops breadcrumbs at 10 s too
    public void TheTable(string kindName, string platformName, int seconds)
    {
        var kind = System.Enum.Parse<FilterKind>(kindName); var platform = System.Enum.Parse<ChannelPlatform>(platformName);
        var d = FilterDeadlinePolicy.For(kind, platform);
        if (seconds < 0) Assert.Null(d); else Assert.Equal(TimeSpan.FromSeconds(seconds), d);
    }

    [Theory]
    [InlineData("Log")]
    [InlineData("Network")]
    [InlineData("Breadcrumb")]
    public void NoPlatformYetUsesTheDefault(string kindName)
    {
        var kind = System.Enum.Parse<FilterKind>(kindName);
        Assert.Equal(FilterDeadlinePolicy.DefaultDeadline, FilterDeadlinePolicy.For(kind, null));
    }
}

public class SdkFilterRequestsTests
{
    [Theory]
    [InlineData("Log", "Android")]
    [InlineData("Network", "Android")]
    [InlineData("Log", "Ios")]
    [InlineData("Network", "Ios")]
    [InlineData("Breadcrumb", "Ios")]
    public void RequestIsForgottenBeforeTheSdkRecyclesItAndALateReplyMustNotWrite(string kindName, string platformName)
    {
        var kind = System.Enum.Parse<FilterKind>(kindName); var platform = System.Enum.Parse<ChannelPlatform>(platformName);
        var time = new ManualTime();
        var r = new SdkFilterRequests(time);
        var t = r.Begin(kind, platform)!;
        time.Advance(TimeSpan.FromSeconds(9.5)); // after ours, before the SDK's 10 s
        Assert.False(t.TryComplete());
        Assert.Equal(0, r.PendingCount);
    }

    [Fact]
    public void AnswerBeforeTheDeadlineMayWriteExactlyOnce()
    {
        var time = new ManualTime();
        var r = new SdkFilterRequests(time);
        var t = r.Begin(FilterKind.Log, ChannelPlatform.Android)!;
        time.Advance(TimeSpan.FromSeconds(3));
        Assert.True(t.TryComplete());
        Assert.False(t.TryComplete());
        time.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal(0, r.PendingCount);
    }

    [Fact]
    public void AndroidBreadcrumbsHaveNoTimerAndALateReplyStillWrites()
    {
        var time = new ManualTime();
        var r = new SdkFilterRequests(time);
        var t = r.Begin(FilterKind.Breadcrumb, ChannelPlatform.Android)!;
        Assert.Equal(0, time.ScheduledCount);
        time.Advance(TimeSpan.FromMinutes(10));
        Assert.True(t.TryComplete());
    }

    [Fact]
    public void BeyondTheCapTheRequestIsNotRegisteredSoItStaysUnansweredNeverPassedThrough()
    {
        var r = new SdkFilterRequests(new ManualTime(), maxPending: 1);
        Assert.NotNull(r.Begin(FilterKind.Log, ChannelPlatform.Android));
        Assert.Null(r.Begin(FilterKind.Log, ChannelPlatform.Android));
    }

    [Fact]
    public void AStalledBreadcrumbKindDoesNotStarveLogOrNetwork()
    {
        var r = new SdkFilterRequests(new ManualTime(), maxPending: 2);
        Assert.NotNull(r.Begin(FilterKind.Breadcrumb, ChannelPlatform.Android));
        Assert.NotNull(r.Begin(FilterKind.Breadcrumb, ChannelPlatform.Android));
        Assert.Null(r.Begin(FilterKind.Breadcrumb, ChannelPlatform.Android));
        Assert.NotNull(r.Begin(FilterKind.Log, ChannelPlatform.Android));
        Assert.NotNull(r.Begin(FilterKind.Network, ChannelPlatform.Android));
    }
}
