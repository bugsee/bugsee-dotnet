using System;
using BugseePlugin.Internal.Adapters.Droid;
using BugseePlugin.Internal.Reports;
using Xunit;

namespace BugseePlugin.Tests.Adapters.Android;

public class AndroidReportHandlerGlueTests
{
    private const string Live = "BugseeReportHandlerThread";
    private const string Bounded = "bugsee-report-handler-bounded";

    private sealed class Rig
    {
        public readonly ManualScheduler Scheduler = new();
        public readonly FakeReportHandler Handler = new();
        public IManagedReportHandler? Active;
        public readonly AndroidReportHandlerGlue Glue;
        public int Completions;
        public Action Completion => () => Completions++;

        public Rig(bool handler = true)
        {
            if (handler) Active = Handler;
            Glue = new AndroidReportHandlerGlue(() => Active, new ReportDeliveryGuard(), Scheduler);
        }
    }

    [Fact]
    public void ACompletedHandlerCompletesTheSdkExactlyOnce()
    {
        var r = new Rig();
        r.Glue.OnHook(ReportHook.Before, new object(), "r1", Live, false, r.Completion);
        Assert.Single(r.Handler.Calls);
        Assert.Equal(1, r.Completions);
        r.Scheduler.FireAll(); // a late deadline must not complete a second time
        Assert.Equal(1, r.Completions);
    }

    [Fact]
    public void AnAsynchronousHandlerCompletesWhenItSaysSoAndNotBefore()
    {
        var r = new Rig();
        Action? finish = null;
        r.Handler.Behavior = (_, _, done) => finish = done;
        r.Glue.OnHook(ReportHook.Before, new object(), "r1", Live, false, r.Completion);
        Assert.Equal(0, r.Completions);
        finish!();
        Assert.Equal(1, r.Completions);
        finish();
        Assert.Equal(1, r.Completions);
    }

    [Fact]
    public void AThrowingHandlerStillCompletes()
    {
        var r = new Rig();
        r.Handler.Behavior = (_, _, _) => throw new InvalidOperationException("customer secret");
        r.Glue.OnHook(ReportHook.Before, new object(), "r1", Live, false, r.Completion);
        Assert.Equal(1, r.Completions);
    }

    [Fact]
    public void AThrowingHandlerOnAfterStillCompletesAndStaysEligibleForRedelivery()
    {
        var r = new Rig();
        r.Handler.Behavior = (_, _, _) => throw new InvalidOperationException("x");
        r.Glue.OnHook(ReportHook.After, new object(), "r1", Live, false, r.Completion);
        Assert.Equal(1, r.Completions);

        r.Handler.Behavior = null; // the redelivery works this time
        r.Glue.OnHook(ReportHook.After, new object(), "r1", Live, false, r.Completion);
        Assert.Equal(2, r.Handler.Calls.Count);
        Assert.Equal(2, r.Completions);
    }

    [Fact]
    public void ASilentHandlerIsCutOffByTheDeadlineAndTheLateDoneIsIgnored()
    {
        var r = new Rig();
        Action? finish = null;
        r.Handler.Behavior = (_, _, done) => finish = done;
        r.Glue.OnHook(ReportHook.Before, new object(), "r1", Live, false, r.Completion);
        r.Scheduler.FireAll();
        Assert.Equal(1, r.Completions);
        finish!();
        Assert.Equal(1, r.Completions);
    }

    [Fact]
    public void TheDeadlineIsUnderTheSdkPerHandlerBudget()
    {
        var r = new Rig();
        r.Handler.Behavior = (_, _, _) => { };
        r.Glue.OnHook(ReportHook.Before, new object(), "r1", Live, false, r.Completion);
        Assert.Equal(TimeSpan.FromSeconds(18), r.Scheduler.LastDelay);
        Assert.True(r.Glue.Deadline < ReportHandlerPolicy.Get(BugseePlugin.Internal.Safety.NativePlatform.Android, ReportPath.Live).PerHandlerBudget);
    }

    [Fact]
    public void TheManagedDeadlineIsDerivedFromTheJavaWatchdogAndFiresFirst()
    {
        var java = System.IO.File.ReadAllText(System.IO.Path.Combine(
            RepoPaths.NextRoot, "src", "Bugsee.Android.Bindings", "Java", "com", "bugsee", "dotnet", "wrapper", "DotNetWrapper.java"));
        var m = System.Text.RegularExpressions.Regex.Match(java, @"REPORT_HOOK_WATCHDOG_MS\s*=\s*([\d_]+)L");
        Assert.True(m.Success);
        var nativeMs = long.Parse(m.Groups[1].Value.Replace("_", ""));
        Assert.Equal(TimeSpan.FromMilliseconds(nativeMs), AndroidReportHandlerGlue.NativeWatchdog);
        Assert.True(new AndroidReportHandlerGlue(() => null).Deadline < TimeSpan.FromMilliseconds(nativeMs));
    }

    [Fact]
    public void AnAfterSettledByTheWatchdogBeforeDoneIsRedeliveredNotSkipped()
    {
        var r = new Rig();
        r.Handler.Behavior = (_, _, _) => { }; // never says done
        r.Glue.OnHook(ReportHook.After, new object(), "r1", Live, false, r.Completion);
        Assert.Equal(0, r.Completions);
        r.Scheduler.FireAll();
        Assert.Equal(1, r.Completions);

        r.Handler.Behavior = null;
        r.Glue.OnHook(ReportHook.After, new object(), "r1", Live, false, r.Completion);
        Assert.Equal(2, r.Handler.Calls.Count);
        Assert.Equal(2, r.Completions);
    }

    [Fact]
    public void AnAfterIsNotMarkedAppliedUntilDoneIsCalled()
    {
        var r = new Rig();
        Action? finish = null;
        r.Handler.Behavior = (_, _, done) => finish = done;
        r.Glue.OnHook(ReportHook.After, new object(), "r1", Live, false, r.Completion);
        // handler returned but has not called done: a concurrent delivery is in progress, not applied
        r.Glue.OnHook(ReportHook.After, new object(), "r1", Live, false, r.Completion);
        Assert.Single(r.Handler.Calls);
        finish!();
        r.Glue.OnHook(ReportHook.After, new object(), "r1", Live, false, r.Completion);
        Assert.Single(r.Handler.Calls); // now applied: skipped
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ATerminatingProcessNeverRoundTripsAndCompletesNow(bool before)
    {
        var r = new Rig();
        r.Glue.OnHook(before ? ReportHook.Before : ReportHook.After, new object(), "r1", Live, true, r.Completion);
        Assert.Empty(r.Handler.Calls);
        Assert.Equal(1, r.Completions);
        Assert.Equal(0, r.Scheduler.PendingCount); // nothing waited for
    }

    [Fact]
    public void TheBoundedEarlyRecoveryPathCompletesNativelyWithoutTheHandler()
    {
        var r = new Rig();
        r.Glue.OnHook(ReportHook.After, new object(), "r1", Bounded, false, r.Completion);
        Assert.Empty(r.Handler.Calls);
        Assert.Equal(1, r.Completions);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("main")]
    [InlineData("")]
    public void AnUnknownThreadNeverRoundTrips(string? thread)
    {
        var r = new Rig();
        r.Glue.OnHook(ReportHook.Before, new object(), "r1", thread, false, r.Completion);
        Assert.Empty(r.Handler.Calls);
        Assert.Equal(1, r.Completions);
    }

    [Fact]
    public void NoHandlerAndNoReportBothCompleteImmediately()
    {
        var none = new Rig(handler: false);
        none.Glue.OnHook(ReportHook.Before, new object(), "r1", Live, false, none.Completion);
        Assert.Equal(1, none.Completions);

        var r = new Rig();
        r.Glue.OnHook(ReportHook.Before, null, "r1", Live, false, r.Completion);
        Assert.Empty(r.Handler.Calls);
        Assert.Equal(1, r.Completions);
    }

    [Fact]
    public void ADuplicateAfterDeliveryIsSkippedButStillCompletes()
    {
        var r = new Rig();
        r.Glue.OnHook(ReportHook.After, new object(), "r1", Live, false, r.Completion);
        r.Glue.OnHook(ReportHook.After, new object(), "r1", Live, false, r.Completion);
        Assert.Single(r.Handler.Calls);
        Assert.Equal(2, r.Completions);
    }

    [Fact]
    public void BeforeIsNotDeduplicated()
    {
        var r = new Rig();
        r.Glue.OnHook(ReportHook.Before, new object(), "r1", Live, false, r.Completion);
        r.Glue.OnHook(ReportHook.Before, new object(), "r1", Live, false, r.Completion);
        Assert.Equal(2, r.Handler.Calls.Count);
    }

    [Fact]
    public void AnAfterWithoutAnIdRunsUnguarded()
    {
        var r = new Rig();
        r.Glue.OnHook(ReportHook.After, new object(), null, Live, false, r.Completion);
        r.Glue.OnHook(ReportHook.After, new object(), null, Live, false, r.Completion);
        Assert.Equal(2, r.Handler.Calls.Count);
    }

    [Fact]
    public void AThrowingCompletionNeverEscapesIntoNative()
    {
        var r = new Rig();
        r.Glue.OnHook(ReportHook.Before, new object(), "r1", Live, false, () => throw new InvalidOperationException("native"));
        r.Glue.OnHook(ReportHook.Before, new object(), "r1", Bounded, false, () => throw new InvalidOperationException("native"));
    }

    [Fact]
    public void TheCoreForwardsTheHooksAsNonTerminatingAndTheThreadNameDecides()
    {
        var h = new Harness();
        var done = 0;
        h.Core.OnReport(ReportHook.Before, new object(), "r1", Live, () => done++);
        Assert.Single(h.Handler.Calls);
        h.Core.OnReport(ReportHook.Before, new object(), "r1", Bounded, () => done++);
        Assert.Single(h.Handler.Calls);
        Assert.Equal(2, done);
    }
}
