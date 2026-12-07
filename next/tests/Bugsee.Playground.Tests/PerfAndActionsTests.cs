using System.Text.RegularExpressions;
using Bugsee.Playground.Core;
using BugseePlugin;
using Xunit;

namespace Bugsee.Playground.Tests;

public class CheckoutPlanTests
{
    [Fact]
    public void The_checkout_takes_about_1_2_seconds_in_several_steps()
    {
        Assert.InRange(CheckoutPlan.Total.TotalMilliseconds, 1100, 1300);
        Assert.True(CheckoutPlan.Steps.Count >= 3);
        Assert.Equal(CheckoutPlan.Total, TimeSpan.FromTicks(CheckoutPlan.Steps.Sum(s => s.Duration.Ticks)));
        Assert.Equal(CheckoutPlan.Steps.Count, CheckoutPlan.Steps.Select(s => s.Operation).Distinct().Count());
        Assert.All(CheckoutPlan.Steps, s => Assert.StartsWith("pg.", s.Operation));
    }

    [Fact]
    public void Slow_render_is_past_the_frozen_frame_threshold() => Assert.True(CheckoutPlan.SlowRender > TimeSpan.FromMilliseconds(700));
}

public class CheckoutRunnerTests
{
    private sealed class FakeSpan : IBugseeTransaction
    {
        public readonly List<string> Log;
        public FakeSpan(string operation, List<string> log) { Operation = operation; Log = log; }
        public string Operation { get; }
        public string? Description { get; private set; }
        public string? Name { get; private set; }
        public bool IsFinished { get; private set; }
        public BugseeSpanStatus? Status { get; private set; }
        public int FinishCalls { get; private set; }
        public IBugseeSpan SetName(string name) { Name = name; return this; }
        public IBugseeSpan SetDescription(string? description) { Description = description; return this; }
        public IBugseeSpan SetAttribute(string key, object value) => this;
        public IBugseeSpan SetStatus(BugseeSpanStatus status) { Status = status; return this; }
        public IBugseeSpan StartChild(string operation, string? description = null)
        {
            Log.Add("start:" + operation);
            var c = new FakeSpan(operation, Log) { Description = description };
            Children.Add(c);
            return c;
        }
        public List<FakeSpan> Children { get; } = new();
        public void Finish(BugseeSpanStatus? status = null)
        {
            FinishCalls++;
            IsFinished = true;
            Status = status ?? Status;
            Log.Add("finish:" + Operation + ":" + (status?.ToString() ?? "-"));
        }
        public void Dispose() { }
    }

    [Fact]
    public async Task Runs_every_step_as_a_finished_ok_child_then_finishes_the_transaction()
    {
        var log = new List<string>();
        var tx = new FakeSpan(CheckoutPlan.TransactionOperation, log);
        var delays = new List<TimeSpan>();
        var ok = await CheckoutRunner.RunAsync(tx, d => { delays.Add(d); return Task.CompletedTask; });
        Assert.True(ok);
        Assert.Equal(CheckoutPlan.Steps.Select(s => s.Duration), delays);
        Assert.Equal(CheckoutPlan.Steps.Select(s => s.Operation), tx.Children.Select(c => c.Operation));
        Assert.All(tx.Children, c => { Assert.True(c.IsFinished); Assert.Equal(BugseeSpanStatus.Ok, c.Status); Assert.Equal(1, c.FinishCalls); });
        Assert.Equal(1, tx.FinishCalls);
        Assert.Equal(BugseeSpanStatus.Ok, tx.Status);
        Assert.Equal("finish:" + CheckoutPlan.TransactionOperation + ":Ok", log[^1]);
    }

    [Fact]
    public async Task A_failing_step_finishes_it_and_the_transaction_with_error_and_stops()
    {
        var tx = new FakeSpan(CheckoutPlan.TransactionOperation, new List<string>());
        var ok = await CheckoutRunner.RunAsync(tx, _ => Task.CompletedTask, failAtStep: 1);
        Assert.False(ok);
        Assert.Equal(2, tx.Children.Count);
        Assert.Equal(BugseeSpanStatus.Ok, tx.Children[0].Status);
        Assert.Equal(BugseeSpanStatus.Error, tx.Children[1].Status);
        Assert.Equal(BugseeSpanStatus.Error, tx.Status);
        Assert.Equal(1, tx.FinishCalls);
    }

    [Fact]
    public async Task A_cancelled_delay_finishes_the_span_as_cancelled_and_rethrows()
    {
        var tx = new FakeSpan(CheckoutPlan.TransactionOperation, new List<string>());
        await Assert.ThrowsAsync<OperationCanceledException>(() => CheckoutRunner.RunAsync(tx, _ => Task.FromCanceled(new CancellationToken(true))));
        Assert.Equal(BugseeSpanStatus.Cancelled, tx.Children[0].Status);
        Assert.Equal(BugseeSpanStatus.Cancelled, tx.Status);
        Assert.Equal(1, tx.FinishCalls);
    }
}

public class ActionListTests
{
    private static IEnumerable<string> CoverageIds(PlaygroundScreen s) => ApiCoverage.Entries.Where(e => e.Screen == s).Select(e => e.ActionId).Distinct();

    [Fact]
    public void Every_Capture_coverage_action_id_has_a_descriptor()
    {
        var ids = CaptureActions.All.Select(a => a.Id).ToHashSet();
        var missing = CoverageIds(PlaygroundScreen.Capture).Where(id => !ids.Contains(id)).ToArray();
        Assert.True(missing.Length == 0, "Missing Capture actions:\n" + string.Join("\n", missing));
    }

    [Fact]
    public void Every_Perf_coverage_action_id_has_a_descriptor()
    {
        var ids = PerfActions.All.Select(a => a.Id).ToHashSet();
        var missing = CoverageIds(PlaygroundScreen.Perf).Where(id => !ids.Contains(id)).ToArray();
        Assert.True(missing.Length == 0, "Missing Perf actions:\n" + string.Join("\n", missing));
    }

    [Fact]
    public void Ids_are_unique_well_formed_and_in_their_own_namespace()
    {
        var capture = CaptureActions.All.Concat(NetworkScenarios.All.Select(s => s.Descriptor)).Select(a => a.Id).ToArray();
        var perf = PerfActions.All.Select(a => a.Id).ToArray();
        Assert.Equal(capture.Length, capture.Distinct().Count());
        Assert.Equal(perf.Length, perf.Distinct().Count());
        Assert.All(capture, id => Assert.Matches(@"^capture\.[a-z0-9-]+(\.[a-z0-9-]+)+$", id));
        Assert.All(perf, id => Assert.Matches(@"^perf\.[a-z0-9-]+(\.[a-z0-9-]+)+$", id));
    }

    [Fact]
    public void The_task_scope_is_present()
    {
        var ids = CaptureActions.All.Select(a => a.Id).ToHashSet();
        foreach (var id in new[] { "capture.log.write", "capture.console.write-line", "capture.console.write-error", "capture.log.ilogger", "capture.log.native", "capture.log.burst",
                     "capture.log.filter-set", "capture.network.filter-set", "capture.network.add-event", "capture.network.websocket", "capture.network.native-request" })
        {
            Assert.Contains(id, ids);
        }
        var perf = PerfActions.All.Select(a => a.Id).ToHashSet();
        foreach (var id in new[] { "perf.checkout", "perf.slow-render", "perf.span.http" })
        {
            Assert.Contains(id, perf);
        }
    }

    [Fact]
    public void No_call_text_mentions_a_Bugsee_host_or_a_token()
    {
        var all = CaptureActions.All.Concat(PerfActions.All).Select(a => a.CallText + " " + a.Expect);
        Assert.All(all, t => Assert.DoesNotMatch(new Regex(@"bugsee\.com|[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}", RegexOptions.IgnoreCase), t));
    }
}
