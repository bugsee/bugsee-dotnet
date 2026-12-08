using System;
using BugseePlugin.Internal.Reports;
using Xunit;

namespace BugseePlugin.Tests.Reports;

public class ReportDeliveryGuardTests
{
    [Fact]
    public void RedeliveryOfTheSameReportRunsTheWorkOnce()
    {
        var guard = new ReportDeliveryGuard();
        var runs = 0;
        Assert.Equal(DeliveryOutcome.Applied, guard.Run("r1", () => runs++));
        Assert.Equal(DeliveryOutcome.AlreadyApplied, guard.Run("r1", () => runs++));
        Assert.Equal(DeliveryOutcome.AlreadyApplied, guard.Run("r1", () => runs++));
        Assert.Equal(1, runs);
    }

    [Fact]
    public void DifferentReportsAreIndependent()
    {
        var guard = new ReportDeliveryGuard();
        var runs = 0;
        guard.Run("r1", () => runs++);
        guard.Run("r2", () => runs++);
        Assert.Equal(2, runs);
    }

    [Fact]
    public void AFaultedAttemptCanBeRetriedByTheNextDelivery()
    {
        var guard = new ReportDeliveryGuard();
        var runs = 0;
        Assert.Equal(DeliveryOutcome.Faulted, guard.Run("r1", () => { runs++; throw new InvalidOperationException(); }));
        Assert.False(guard.HasApplied("r1"));
        Assert.Equal(DeliveryOutcome.Applied, guard.Run("r1", () => runs++));
        Assert.Equal(2, runs);
    }

    [Fact]
    public void ConcurrentDeliveryOfTheSameKeyIsSkippedWhileRunning()
    {
        var guard = new ReportDeliveryGuard();
        var inner = DeliveryOutcome.Applied;
        guard.Run("r1", () => inner = guard.Run("r1", () => throw new InvalidOperationException("must not run")));
        Assert.Equal(DeliveryOutcome.InProgress, inner);
    }

    [Fact]
    public void OldestAppliedKeysAreForgottenBeyondCapacity()
    {
        var guard = new ReportDeliveryGuard(capacity: 2);
        guard.Run("a", () => { });
        guard.Run("b", () => { });
        guard.Run("c", () => { });
        Assert.False(guard.HasApplied("a"));
        Assert.True(guard.HasApplied("b"));
        Assert.True(guard.HasApplied("c"));
    }
}
