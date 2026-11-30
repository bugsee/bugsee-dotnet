using System;
using System.Threading;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Reports;

/// <summary>Why a <see cref="CompletionGate"/> settled.</summary>
internal enum SettleReason
{
    None = 0,
    /// <summary>The work finished and called <see cref="CompletionGate.Complete"/>.</summary>
    Completed,
    /// <summary>The work failed; the completion ran anyway.</summary>
    Faulted,
    /// <summary>The deadline fired before the SDK or the work completed.</summary>
    DeadlineElapsed,
    /// <summary>Terminating path: settled immediately, nothing waited for.</summary>
    Immediate,
}

/// <summary>Injectable one-shot scheduler so tests (and platforms) control time.</summary>
internal interface IDeadlineScheduler
{
    /// <summary>Runs <paramref name="callback"/> once after <paramref name="delay"/>; disposing cancels it.</summary>
    IDisposable Schedule(TimeSpan delay, Action callback);
}

/// <summary><see cref="System.Threading.Timer"/> based scheduler.</summary>
internal sealed class TimerDeadlineScheduler : IDeadlineScheduler
{
    public IDisposable Schedule(TimeSpan delay, Action callback)
    {
        if (callback == null) throw new ArgumentNullException(nameof(callback));
        return new Timer(_ => callback(), null, delay, Timeout.InfiniteTimeSpan);
    }
}

/// <summary>
/// Settles a completion callback exactly once (workbook 8.1.2, 11.4): whichever of "work completed", "work faulted",
/// "deadline elapsed" or "terminating, do not wait" happens first runs the callback; every later attempt is a no-op,
/// so the completion is never called twice and never skipped (a stalled pipeline is worse than a missing
/// contribution). Nothing here blocks: there is no wait, no join and no synchronous round trip, so a terminating
/// process (8.1.1, ~3 s on a dying process) is never held up. A completion that throws is swallowed and flagged
/// (<see cref="CompletionFaultText"/>, class name only): it must not unwind into the native caller.
/// Not public API; the facade will hide it.
/// </summary>
internal sealed class CompletionGate
{
    private readonly Action _completion;
    private int _settled;
    private int _reason;
    private string? _faultText;
    private IDisposable? _deadline;

    public CompletionGate(Action completion, IDeadlineScheduler? scheduler = null, TimeSpan? deadline = null)
    {
        _completion = completion ?? throw new ArgumentNullException(nameof(completion));
        if (deadline.HasValue)
        {
            if (deadline.Value <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(deadline));
            var s = scheduler ?? new TimerDeadlineScheduler();
            var timer = s.Schedule(deadline.Value, () => Settle(SettleReason.DeadlineElapsed));
            _deadline = timer;
            if (Volatile.Read(ref _settled) == 1)
            {
                timer.Dispose();
            }
        }
    }

    /// <summary>
    /// For <c>isTerminating == true</c> (and any path where the managed runtime may be gone): settles now, schedules
    /// nothing, waits for nothing.
    /// </summary>
    public static CompletionGate Immediate(Action completion)
    {
        var gate = new CompletionGate(completion);
        gate.Settle(SettleReason.Immediate);
        return gate;
    }

    public bool IsSettled => Volatile.Read(ref _settled) == 1;

    public SettleReason Reason => (SettleReason)Volatile.Read(ref _reason);

    /// <summary>Set when the completion callback itself threw; the text names the exception class only.</summary>
    public string? CompletionFaultText => Volatile.Read(ref _faultText);

    /// <summary>The work finished. True when this call was the one that ran the completion.</summary>
    public bool Complete() => Settle(SettleReason.Completed);

    /// <summary>The work failed; still runs the completion (once).</summary>
    public bool Fault() => Settle(SettleReason.Faulted);

    /// <summary>
    /// Runs <paramref name="work"/> and settles as Faulted if it throws. A successful return does NOT settle: the work
    /// may finish asynchronously and calls <see cref="Complete"/> itself.
    /// </summary>
    public void Run(Action work)
    {
        if (work == null) throw new ArgumentNullException(nameof(work));
        try
        {
            work();
        }
        catch (Exception)
        {
            Settle(SettleReason.Faulted);
        }
    }

    private bool Settle(SettleReason reason)
    {
        if (Interlocked.CompareExchange(ref _settled, 1, 0) != 0)
        {
            return false;
        }

        Volatile.Write(ref _reason, (int)reason);
        Interlocked.Exchange(ref _deadline, null)?.Dispose();
        try
        {
            _completion();
        }
        catch (Exception error)
        {
            Volatile.Write(ref _faultText, SafeError.Describe("Report completion callback", error));
        }
        return true;
    }
}
