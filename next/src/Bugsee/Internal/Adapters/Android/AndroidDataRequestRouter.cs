using System;
using System.Threading;
using BugseePlugin.Internal.Reports;

namespace BugseePlugin.Internal.Adapters.Droid;

/// <summary>
/// Answers the SDK's <c>requestData</c> (workbook Part 7). The contract, from the pinned SDK: it is called on the MAIN
/// thread, the answer is a string or null, only the view hierarchy ("vh") is ever asked for, and the SDK waits
/// <see cref="BudgetMillis"/> (500 ms, plus a 250 ms margin when the snapshot was not created on main). This class never
/// blocks the calling (main) thread: it hands the request to the source with a reply callback and arms a deadline that
/// answers null before the budget is spent. The reply is delivered exactly once; a second reply (late source, deadline)
/// is dropped. An unknown type, no source, or a throwing source all answer null. The view-hierarchy source itself is a
/// later task: until it exists the answer is null.
/// </summary>
internal sealed class AndroidDataRequestRouter
{
    /// <summary><c>DataRequestTypes.VIEW_HIERARCHY</c>; pinned by a test against the SDK source.</summary>
    public const string ViewHierarchyType = "vh";

    /// <summary><c>DataRequestTypes.VIEW_HIERARCHY_TIMEOUT_MS</c>; pinned by a test against the SDK source.</summary>
    public const int BudgetMillis = 500;

    /// <summary>Kept under the budget so the null answer lands before the SDK stops waiting.</summary>
    public static readonly TimeSpan DeadlineMargin = TimeSpan.FromMilliseconds(100);

    private readonly Func<IViewHierarchySource?> _source;
    private readonly IDeadlineScheduler _scheduler;
    private readonly TimeSpan _deadline;

    public AndroidDataRequestRouter(Func<IViewHierarchySource?> source, IDeadlineScheduler? scheduler = null, TimeSpan? deadline = null)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _scheduler = scheduler ?? new TimerDeadlineScheduler();
        _deadline = deadline ?? (TimeSpan.FromMilliseconds(BudgetMillis) - DeadlineMargin);
    }

    public TimeSpan Deadline => _deadline;

    public void Route(string? dataType, Action<string?> reply)
    {
        if (reply == null) throw new ArgumentNullException(nameof(reply));
        var once = new Once(reply);

        var source = _source();
        if (!string.Equals(dataType, ViewHierarchyType, StringComparison.Ordinal) || source == null)
        {
            once.Reply(null);
            return;
        }

        once.Arm(_scheduler.Schedule(_deadline, () => once.Reply(null)));
        try
        {
            source.Capture(once.Reply);
        }
        catch (Exception)
        {
            once.Reply(null);
        }
    }

    private sealed class Once
    {
        private readonly Action<string?> _reply;
        private int _done;
        private IDisposable? _timer;

        public Once(Action<string?> reply) { _reply = reply; }

        public void Arm(IDisposable timer)
        {
            Volatile.Write(ref _timer, timer);
            if (Volatile.Read(ref _done) == 1) timer.Dispose();
        }

        public void Reply(string? data)
        {
            if (Interlocked.Exchange(ref _done, 1) != 0) return;
            Interlocked.Exchange(ref _timer, null)?.Dispose();
            try { _reply(data); }
            catch (Exception) { /* the SDK's callback must not unwind into the source; nothing is kept */ }
        }
    }
}
