using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Reports;
using BugseePlugin.Internal.Reports;
using BugseePlugin.Internal.Safety;
using BugseePlugin.Tests.Facade.Exceptions;
using Xunit;
using SpinWait = System.Threading.SpinWait;

namespace BugseePlugin.Tests.Facade.Reports;

/// <summary>Plan G4: the report handler around the existing guards (policy, completion gate, delivery guard).</summary>
public class ReportHookRunnerTests
{
    private sealed class Handler : IBugseeReportHandler
    {
        public List<string> Calls { get; } = new();

        public Func<IBugseeReportProxy, CancellationToken, ValueTask> OnBefore { get; set; } = (_, _) => default;

        public Func<IBugseeReportProxy, CancellationToken, ValueTask> OnAfter { get; set; } = (_, _) => default;

        public ValueTask OnBeforeReportCreatedAsync(IBugseeReportProxy report, CancellationToken cancellationToken)
        {
            Calls.Add("before");
            return OnBefore(report, cancellationToken);
        }

        public ValueTask OnAfterReportCreatedAsync(IBugseeReportProxy report, CancellationToken cancellationToken)
        {
            Calls.Add("after");
            return OnAfter(report, cancellationToken);
        }
    }

    private static readonly ReportHookContext Live = new(false, ReportPath.Live);

    private static (ReportHookRunner Runner, FacadeManualScheduler Scheduler) Make(IBugseeReportHandler? handler, NativePlatform? platform = NativePlatform.Android)
    {
        var scheduler = new FacadeManualScheduler();
        return (new ReportHookRunner(() => platform, scheduler) { Handler = handler }, scheduler);
    }

    [Fact]
    public void TheHandlerEditsTheReportAndTheCompletionRunsOnce()
    {
        var handler = new Handler { OnBefore = (r, _) => { r.Summary = "edited"; return default; } };
        var (runner, _) = Make(handler);
        var native = new FakeNativeReportProxy();
        var completions = 0;
        runner.OnBefore(native, Live, () => completions++);
        Assert.Equal("edited", native.Summary);
        Assert.Equal(1, completions);
        Assert.Equal(new[] { "before" }, handler.Calls);
    }

    [Fact]
    public void AnAsynchronousHandlerCompletesWhenItsTaskDoes()
    {
        var source = new TaskCompletionSource();
        var handler = new Handler { OnAfter = (_, _) => new ValueTask(source.Task) };
        var (runner, _) = Make(handler);
        var completions = 0;
        runner.OnAfter(new FakeNativeReportProxy(), Live, () => completions++);
        Assert.Equal(0, completions);
        source.SetResult();
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref completions) == 1, 5000));
    }

    [Fact]
    public void ASilentHandlerIsCutOffAtNinetyPercentOfTheBudgetWithItsTokenCancelledAndTheReportSealed()
    {
        var source = new TaskCompletionSource();
        CancellationToken seen = default;
        IBugseeReportProxy? proxy = null;
        var handler = new Handler { OnAfter = (r, t) => { seen = t; proxy = r; return new ValueTask(source.Task); } };
        var (runner, scheduler) = Make(handler);
        var native = new FakeNativeReportProxy();
        var completions = 0;
        runner.OnAfter(native, Live, () => completions++);
        var budget = ReportHandlerPolicy.Get(NativePlatform.Android, ReportPath.Live).PerHandlerBudget;
        Assert.Equal(TimeSpan.FromTicks((long)(budget.Ticks * 0.9)), scheduler.LastDelay);
        Assert.False(seen.IsCancellationRequested);
        scheduler.FireAll();
        Assert.Equal(1, completions);
        Assert.True(seen.IsCancellationRequested);
        using var log = FacadeDiagnostics.Capture();
        proxy!.Summary = "too late";
        Assert.Null(native.Summary);
        source.SetResult();
        Assert.Equal(1, completions);
    }

    [Fact]
    public void AHandlerThatThrowsSynchronouslyStillCompletesAndItsTextIsNotLogged()
    {
        var handler = new Handler { OnBefore = (_, _) => throw new InvalidOperationException("SECRET-VALUE-123") };
        var (runner, _) = Make(handler);
        var completions = 0;
        using var log = FacadeDiagnostics.Capture();
        runner.OnBefore(new FakeNativeReportProxy(), Live, () => completions++);
        Assert.Equal(1, completions);
        Assert.Contains(log.Messages, m => m.Contains("InvalidOperationException"));
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Fact]
    public void AHandlerWhoseTaskFaultsStillCompletes()
    {
        var handler = new Handler { OnBefore = (_, _) => new ValueTask(Task.FromException(new InvalidOperationException("SECRET"))) };
        var (runner, _) = Make(handler);
        var completions = 0;
        using var log = FacadeDiagnostics.Capture();
        runner.OnBefore(new FakeNativeReportProxy(), Live, () => completions++);
        Assert.Equal(1, completions);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Fact]
    public void ACanceledHandlerStillCompletes()
    {
        var handler = new Handler { OnBefore = (_, _) => new ValueTask(Task.FromCanceled(new CancellationToken(true))) };
        var (runner, _) = Make(handler);
        var completions = 0;
        runner.OnBefore(new FakeNativeReportProxy(), Live, () => completions++);
        Assert.Equal(1, completions);
    }

    [Fact]
    public void NoHandlerCompletesAtOnce()
    {
        var (runner, scheduler) = Make(null);
        var completions = 0;
        runner.OnBefore(new FakeNativeReportProxy(), Live, () => completions++);
        runner.OnAfter(new FakeNativeReportProxy(), Live, () => completions++);
        Assert.Equal(2, completions);
        Assert.Equal(0, scheduler.Scheduled);
    }

    [Fact]
    public void WithoutAPlatformTheHandlerIsNeverCalled()
    {
        var handler = new Handler();
        var (runner, _) = Make(handler, platform: null);
        var completions = 0;
        runner.OnBefore(new FakeNativeReportProxy(), Live, () => completions++);
        Assert.Equal(1, completions);
        Assert.Empty(handler.Calls);
    }

    [Fact]
    public void ACompletionThatThrowsDoesNotEscape()
    {
        var (runner, _) = Make(new Handler());
        runner.OnBefore(new FakeNativeReportProxy(), Live, () => throw new InvalidOperationException());
    }

    public static IEnumerable<object[]> AllPaths() =>
        from platform in new[] { NativePlatform.Android, NativePlatform.Ios }
        from path in Enum.GetValues<ReportPath>()
        from terminating in new[] { false, true }
        select new object[] { (int)platform, (int)path, terminating };

    [Theory]
    [MemberData(nameof(AllPaths))]
    public void TheHandlerIsCalledExactlyWhenThePolicySaysToRoundTrip(int platformValue, int pathValue, bool terminating)
    {
        var platform = (NativePlatform)platformValue;
        var path = (ReportPath)pathValue;
        var handler = new Handler();
        var (runner, _) = Make(handler, platform);
        var completions = 0;
        runner.OnBefore(new FakeNativeReportProxy(), new ReportHookContext(terminating, path), () => completions++);
        Assert.Equal(1, completions);
        Assert.Equal(ReportHandlerPolicy.ShouldRoundTripToManaged(platform, path, terminating), handler.Calls.Count == 1);
    }

    [Fact]
    public void ADyingProcessNeverReachesTheHandlerAndNeverWaits()
    {
        var handler = new Handler();
        var (runner, scheduler) = Make(handler);
        var completions = 0;
        runner.OnBefore(new FakeNativeReportProxy(), new ReportHookContext(true, ReportPath.DyingProcess), () => completions++);
        runner.OnAfter(new FakeNativeReportProxy(), new ReportHookContext(true, ReportPath.Live), () => completions++);
        Assert.Equal(2, completions);
        Assert.Empty(handler.Calls);
        Assert.Equal(0, scheduler.Scheduled);
    }

    [Fact]
    public void AfterIsAtLeastOnceSoARepeatedDeliveryOfASucceededReportIsSkipped()
    {
        var handler = new Handler();
        var (runner, _) = Make(handler);
        var completions = 0;
        runner.OnAfter(new FakeNativeReportProxy { Id = "r1" }, Live, () => completions++);
        runner.OnAfter(new FakeNativeReportProxy { Id = "r1" }, Live, () => completions++);
        Assert.Equal(2, completions);
        Assert.Equal(new[] { "after" }, handler.Calls);
    }

    [Fact]
    public void AFailedAfterIsRetriedOnTheNextDelivery()
    {
        var attempts = 0;
        var handler = new Handler { OnAfter = (_, _) => ++attempts == 1 ? throw new InvalidOperationException() : default };
        var (runner, _) = Make(handler);
        using var log = FacadeDiagnostics.Capture();
        runner.OnAfter(new FakeNativeReportProxy { Id = "r1" }, Live, () => { });
        runner.OnAfter(new FakeNativeReportProxy { Id = "r1" }, Live, () => { });
        runner.OnAfter(new FakeNativeReportProxy { Id = "r1" }, Live, () => { });
        Assert.Equal(2, attempts);
    }

    [Fact]
    public void BeforeIsNotGuardedBecauseItIsAtMostOnce()
    {
        var handler = new Handler();
        var (runner, _) = Make(handler);
        runner.OnBefore(new FakeNativeReportProxy { Id = "r1" }, Live, () => { });
        runner.OnBefore(new FakeNativeReportProxy { Id = "r1" }, Live, () => { });
        Assert.Equal(2, handler.Calls.Count);
    }

    [Fact]
    public void TwoReportsAtTheSameTimeAreIndependent()
    {
        var gates = new List<TaskCompletionSource>();
        var handler = new Handler { OnAfter = (_, _) => { var s = new TaskCompletionSource(); gates.Add(s); return new ValueTask(s.Task); } };
        var (runner, _) = Make(handler);
        var done = new List<string>();
        runner.OnAfter(new FakeNativeReportProxy { Id = "a" }, Live, () => done.Add("a"));
        runner.OnAfter(new FakeNativeReportProxy { Id = "b" }, Live, () => done.Add("b"));
        gates[1].SetResult();
        Assert.True(SpinWait.SpinUntil(() => { lock (done) return done.Count == 1; }, 5000));
        gates[0].SetResult();
        Assert.True(SpinWait.SpinUntil(() => { lock (done) return done.Count == 2; }, 5000));
        Assert.Equal(new[] { "b", "a" }, done);
    }

    [Fact]
    public void AThrowingCancellationCallbackStillCompletesTheNativeHookOnce()
    {
        var source = new TaskCompletionSource();
        var handler = new Handler
        {
            OnAfter = (_, t) =>
            {
                t.Register(() => throw new InvalidOperationException("app callback"));
                return new ValueTask(source.Task);
            },
        };
        var (runner, scheduler) = Make(handler);
        var completions = 0;
        runner.OnAfter(new FakeNativeReportProxy(), Live, () => completions++);
        scheduler.FireAll();
        Assert.Equal(1, completions);
    }
}
