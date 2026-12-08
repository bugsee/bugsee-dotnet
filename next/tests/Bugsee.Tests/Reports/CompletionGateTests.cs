using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BugseePlugin.Internal.Reports;
using Xunit;

namespace BugseePlugin.Tests.Reports;

public class CompletionGateTests
{
    private sealed class ManualScheduler : IDeadlineScheduler
    {
        public List<(TimeSpan Delay, Action Callback, ManualHandle Handle)> Scheduled { get; } = new();

        public IDisposable Schedule(TimeSpan delay, Action callback)
        {
            var h = new ManualHandle();
            Scheduled.Add((delay, callback, h));
            return h;
        }

        public void FireAll()
        {
            foreach (var (_, cb, h) in Scheduled)
            {
                if (!h.Disposed) cb();
            }
        }
    }

    private sealed class ManualHandle : IDisposable
    {
        public bool Disposed { get; private set; }
        public void Dispose() => Disposed = true;
    }

    [Fact]
    public void CompletionRunsExactlyOnceNoMatterHowManyTimesItIsSettled()
    {
        var count = 0;
        var gate = new CompletionGate(() => count++);
        Assert.True(gate.Complete());
        Assert.False(gate.Complete());
        Assert.False(gate.Fault());
        Assert.Equal(1, count);
        Assert.Equal(SettleReason.Completed, gate.Reason);
    }

    [Fact]
    public async Task ConcurrentSettlersStillRunItOnce()
    {
        var count = 0;
        var gate = new CompletionGate(() => System.Threading.Interlocked.Increment(ref count));
        var tasks = new List<Task>();
        for (var i = 0; i < 32; i++)
        {
            tasks.Add(Task.Run(() => gate.Complete()));
            tasks.Add(Task.Run(() => gate.Fault()));
        }
        await Task.WhenAll(tasks);
        Assert.Equal(1, count);
    }

    [Fact]
    public void DeadlineSettlesWhenNobodyCompletes()
    {
        var count = 0;
        var scheduler = new ManualScheduler();
        var gate = new CompletionGate(() => count++, scheduler, TimeSpan.FromSeconds(1.5));
        Assert.Equal(TimeSpan.FromSeconds(1.5), scheduler.Scheduled[0].Delay);
        Assert.False(gate.IsSettled);
        scheduler.FireAll();
        Assert.True(gate.IsSettled);
        Assert.Equal(1, count);
        Assert.Equal(SettleReason.DeadlineElapsed, gate.Reason);
    }

    [Fact]
    public void LateCompletionAfterDeadlineDoesNotCallItAgain()
    {
        var count = 0;
        var scheduler = new ManualScheduler();
        var gate = new CompletionGate(() => count++, scheduler, TimeSpan.FromSeconds(1));
        scheduler.FireAll();
        Assert.False(gate.Complete());
        Assert.Equal(1, count);
    }

    [Fact]
    public void CompletingBeforeTheDeadlineCancelsTheTimerAndNeverFiresTwice()
    {
        var count = 0;
        var scheduler = new ManualScheduler();
        var gate = new CompletionGate(() => count++, scheduler, TimeSpan.FromSeconds(1));
        gate.Complete();
        Assert.True(scheduler.Scheduled[0].Handle.Disposed);
        scheduler.FireAll();
        Assert.Equal(1, count);
        Assert.Equal(SettleReason.Completed, gate.Reason);
    }

    [Fact]
    public void ImmediateGateSettlesNowAndSchedulesNothing()
    {
        // 8.1.1: a terminating process is never held up.
        var count = 0;
        var gate = CompletionGate.Immediate(() => count++);
        Assert.Equal(1, count);
        Assert.Equal(SettleReason.Immediate, gate.Reason);
        Assert.False(gate.Complete());
    }

    [Fact]
    public void FaultingWorkStillCallsTheCompletion()
    {
        var count = 0;
        var gate = new CompletionGate(() => count++);
        gate.Run(() => throw new InvalidOperationException("boom"));
        Assert.Equal(1, count);
        Assert.Equal(SettleReason.Faulted, gate.Reason);
    }

    [Fact]
    public void SuccessfulRunDoesNotSettleBecauseWorkMayFinishLater()
    {
        var count = 0;
        var gate = new CompletionGate(() => count++);
        gate.Run(() => { });
        Assert.Equal(0, count);
        gate.Complete();
        Assert.Equal(1, count);
    }

    [Fact]
    public void ThrowingCompletionDoesNotUnwindIntoTheCallerAndIsFlaggedByClassNameOnly()
    {
        var gate = new CompletionGate(() => throw new InvalidOperationException("token=SECRET"));
        gate.Complete(); // must not throw
        Assert.True(gate.IsSettled);
        Assert.Contains("System.InvalidOperationException", gate.CompletionFaultText!);
        Assert.DoesNotContain("SECRET", gate.CompletionFaultText!);
    }

    [Fact]
    public void RealTimerSchedulerFiresTheDeadline()
    {
        using var signal = new System.Threading.ManualResetEventSlim();
        var gate = new CompletionGate(signal.Set, new TimerDeadlineScheduler(), TimeSpan.FromMilliseconds(20));
        Assert.True(signal.Wait(TimeSpan.FromSeconds(5)));
        Assert.Equal(SettleReason.DeadlineElapsed, gate.Reason);
    }

    [Fact]
    public void NonPositiveDeadlineIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CompletionGate(() => { }, null, TimeSpan.Zero));
    }
}
