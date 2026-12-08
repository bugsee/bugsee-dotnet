using System;
using BugseePlugin.Internal.Reports;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Adapters.Droid;

/// <summary>
/// The managed half of the Android report hooks (workbook 8, sync report 5.3/5.4). The Java adapter already completes
/// natively for a terminating process, with no delegate, and on the bounded early-recovery path; this class repeats the
/// decision from <see cref="ReportHandlerPolicy"/> so the guarantee does not rest on one layer, and runs the customer's
/// handler under a <see cref="CompletionGate"/>:
/// - the completion runs EXACTLY once on every path: handler finished, handler threw, handler never answered (deadline),
///   no handler, terminating, unknown thread, duplicate delivery;
/// - <c>isTerminating == true</c> never reaches the handler and never waits (8.1.1);
/// - a thread that is not the SDK's live handler thread is unknown: complete natively, no round trip (8.1.3);
/// - onAfter is at least once (8.2.2): a report id counts as applied only when the handler called done in time; a second
///   delivery after that is skipped by <see cref="ReportDeliveryGuard"/> and completes immediately; a faulted attempt, or
///   one the deadline settled before done, stays eligible. onBefore is not guarded (at most once).
/// Nothing from an exception or the report goes anywhere (1.6).
/// </summary>
internal sealed class AndroidReportHandlerGlue
{
    /// <summary>
    /// The Java adapter's report-hook watchdog (<c>DotNetWrapper.REPORT_HOOK_WATCHDOG_MS</c>, 20 s). Pinned to the Java
    /// source by a test. The managed deadline is derived from it, so managed always settles first.
    /// </summary>
    public static readonly TimeSpan NativeWatchdog = TimeSpan.FromMilliseconds(20_000);

    /// <summary>Margin kept under the native watchdog so the managed completion lands before it fires.</summary>
    public static readonly TimeSpan DeadlineMargin = TimeSpan.FromSeconds(2);

    private readonly Func<IManagedReportHandler?> _handler;
    private readonly ReportDeliveryGuard _guard;
    private readonly IDeadlineScheduler _scheduler;
    private readonly TimeSpan _deadline;

    public AndroidReportHandlerGlue(
        Func<IManagedReportHandler?> handler,
        ReportDeliveryGuard? guard = null,
        IDeadlineScheduler? scheduler = null,
        TimeSpan? deadline = null)
    {
        _handler = handler ?? throw new ArgumentNullException(nameof(handler));
        _guard = guard ?? new ReportDeliveryGuard();
        _scheduler = scheduler ?? new TimerDeadlineScheduler();
        _deadline = deadline ?? (NativeWatchdog - DeadlineMargin);
    }

    /// <summary>The deadline after which the completion runs even if the handler is silent.</summary>
    public TimeSpan Deadline => _deadline;

    /// <param name="hook">Before or after creation.</param>
    /// <param name="report">The native report object (opaque here).</param>
    /// <param name="reportId">Stable id of the report, for the at-least-once guard; null disables the guard.</param>
    /// <param name="threadName">The calling native thread's name.</param>
    /// <param name="isTerminating">True for a dying process: never round-trips.</param>
    /// <param name="completion">The SDK's completion; always run.</param>
    public void OnHook(ReportHook hook, object? report, string? reportId, string? threadName, bool isTerminating, Action completion)
    {
        if (completion == null) throw new ArgumentNullException(nameof(completion));

        var handler = _handler();
        var path = ReportHandlerPolicy.ClassifyAndroidThread(threadName);
        if (handler == null || report == null || path == null
            || !ReportHandlerPolicy.ShouldRoundTripToManaged(NativePlatform.Android, path.Value, isTerminating))
        {
            CompletionGate.Immediate(completion);
            return;
        }

        if (hook == ReportHook.After && !string.IsNullOrEmpty(reportId))
        {
            var outcome = _guard.Begin(reportId!, out var ticket);
            if (outcome != DeliveryOutcome.Applied)
            {
                // AlreadyApplied, InProgress: another delivery owns the edits; just release the SDK
                CompletionGate.Immediate(completion);
                return;
            }

            CompletionGate? guarded = null;
            guarded = new CompletionGate(
                () =>
                {
                    // Reason is written before the completion runs: only a handler-driven done counts as applied.
                    if (guarded!.Reason == SettleReason.Completed) ticket!.Succeed(); else ticket!.Abandon();
                    completion();
                },
                _scheduler, _deadline);
            var g = guarded;
            g.Run(() => handler.Handle(hook, report, () => g.Complete()));
            return;
        }

        var gate = new CompletionGate(completion, _scheduler, _deadline);
        gate.Run(() => handler.Handle(hook, report, () => gate.Complete()));
    }
}
