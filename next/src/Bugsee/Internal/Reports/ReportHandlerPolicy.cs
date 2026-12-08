using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Reports;

/// <summary>The path a report takes into the handler (workbook 8.1 table).</summary>
internal enum ReportPath
{
    /// <summary>A live report in a healthy process.</summary>
    Live = 0,
    /// <summary>A crash recovered at the next launch (the SDK launched after the runtime existed on Android).</summary>
    Recovered,
    /// <summary>Android early-crash recovery inside Application.onCreate (bounded, may run inline on main).</summary>
    EarlyCrashRecovery,
    /// <summary>A dying process (Android uncaught Java exception: onBefore only).</summary>
    DyingProcess,
}

internal enum HandlerThread
{
    /// <summary>Android dedicated report-handler thread, never main.</summary>
    DedicatedHandlerThread,
    /// <summary>iOS 7.2.0: live handlers run on one serial background queue of the SDK (never main, one call at a time across all reports).</summary>
    SerialBackgroundQueue,
    /// <summary>iOS recovered reports run off main (possibly the launch thread).</summary>
    OffMain,
    /// <summary>Android bounded thread; may run inline on main inside Application.onCreate.</summary>
    BoundedThreadMaybeInlineOnMain,
    /// <summary>The crashing thread of a dying process.</summary>
    DyingProcessThread,
    /// <summary>No producer exists today.</summary>
    NoProducer,
}

internal enum EditDelivery
{
    /// <summary>The SDK waits for the completion; edits made before it reach the report.</summary>
    WaitedFor,
    /// <summary>The SDK does not wait. Edits made inside the cap (before the SDK moves on) count; later ones may not.</summary>
    WithinCapOnly,
    /// <summary>The completion is a no-op and the SDK proceeds when the handler returns; managed edits are wasted.</summary>
    NotWaited,
    /// <summary>onBefore only: nothing to deliver to the managed side.</summary>
    NotApplicable,
}

/// <summary>One row of the per-path table.</summary>
internal sealed record ReportHandlerPolicyRow(
    NativePlatform Platform,
    ReportPath Path,
    bool IsTerminating,
    HandlerThread Thread,
    TimeSpan PerHandlerBudget,
    TimeSpan? ChainBudget,
    bool SdkWaitsForCompletion,
    EditDelivery Edits,
    bool RoundTripToManaged,
    string Note);

/// <summary>
/// Workbook 8.1 as DATA, so the platform adapters decide whether to round-trip to managed code (8.4.7) from one table
/// instead of from scattered conditionals. Sources, per row, are the sync reports (read from the pinned sources:
/// Android 7.7.0, iOS 7.2.0): constants 30 s per handler (ReportHandlerCallbackTimeout default 30), 60 s per chain
/// (ReportHandlerChain.HANDLER_CHAIN_CAP_MILLIS / kBGSReportHandlerChainTimeoutSeconds), 3 s bounded cap
/// (TERMINATING_HANDLER_CAP_MILLIS 3000 / kBGSBoundedReportHandlerCapSeconds 3.0). Corrections from the iOS sync
/// report applied: the iOS recovered-report onAfter race is FIXED in 7.0.0-beta6 (SDK commit 18fbad44, source-read,
/// not measured on a device), so the iOS recovery row is "edits count inside the cap", not the workbook's coin flip.
/// Rules for adapters: when <c>isTerminating</c> is true NEVER round-trip (8.1.1) whatever the row says; an unknown
/// path never round-trips (8.1.3 assume neither main thread nor an unbounded deadline) and the completion is
/// completed natively. Not public API; the facade will hide it.
/// </summary>
internal static class ReportHandlerPolicy
{
    private static readonly TimeSpan Live = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Chain = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan Bounded = TimeSpan.FromSeconds(3);

    /// <summary>Android's live-thread name; the reference implementation tells live from bounded by it (8.4.7).</summary>
    public const string AndroidLiveThreadName = "BugseeReportHandlerThread";

    /// <summary>Android's bounded early-recovery thread name.</summary>
    public const string AndroidBoundedThreadName = "bugsee-report-handler-bounded";

    public static IReadOnlyList<ReportHandlerPolicyRow> Rows { get; } = new[]
    {
        new ReportHandlerPolicyRow(NativePlatform.Android, ReportPath.Live, false, HandlerThread.DedicatedHandlerThread,
            Live, Chain, true, EditDelivery.WaitedFor, true,
            "Dedicated handler thread, never main."),
        new ReportHandlerPolicyRow(NativePlatform.Android, ReportPath.Recovered, false, HandlerThread.DedicatedHandlerThread,
            Live, Chain, true, EditDelivery.WaitedFor, true,
            "When the SDK launches after the runtime exists, the recovered crash runs on the live handler thread with the live budget; onAfter edits reach the crash bundle. NDK crashes included."),
        new ReportHandlerPolicyRow(NativePlatform.Android, ReportPath.EarlyCrashRecovery, false, HandlerThread.BoundedThreadMaybeInlineOnMain,
            Bounded, null, false, EditDelivery.NotWaited, false,
            "Completion is a no-op, the SDK proceeds when the handler returns, may run inline on main in Application.onCreate: complete natively."),
        new ReportHandlerPolicyRow(NativePlatform.Android, ReportPath.DyingProcess, true, HandlerThread.DyingProcessThread,
            Bounded, null, false, EditDelivery.NotApplicable, false,
            "Only for an uncaught Java exception: onBefore only, 3 s cap; onAfter runs on the next launch. Synchronous native work only."),
        new ReportHandlerPolicyRow(NativePlatform.Ios, ReportPath.Live, false, HandlerThread.SerialBackgroundQueue,
            Live, Chain, true, EditDelivery.WaitedFor, true,
            "Serial background queue of the SDK (iOS 7.2.0, bugsee-cocoa#135; 7.1.0 used main). A hang report's handler runs while main is blocked; a handler that hops to main synchronously waits out its 30 s bound and holds every other report's handlers behind it. Tell live from recovered by +[Bugsee reportHandlerCompletionAwaited] (YES = the SDK waits), never by the thread."),
        new ReportHandlerPolicyRow(NativePlatform.Ios, ReportPath.Recovered, false, HandlerThread.OffMain,
            Bounded, null, false, EditDelivery.WithinCapOnly, true,
            "Off main, 3 s cap, completion not waited for. Since 7.0.0-beta6 the drain holds the recovered report until the handlers settle (bounded) and a late completion re-persists until the bundle is assembled: edits inside the window count (source-read, not measured on a device); late or after-the-process-ends edits are lost."),
        new ReportHandlerPolicyRow(NativePlatform.Ios, ReportPath.EarlyCrashRecovery, false, HandlerThread.OffMain,
            Bounded, null, false, EditDelivery.WithinCapOnly, true,
            "iOS has no separate early path: as recovered."),
        new ReportHandlerPolicyRow(NativePlatform.Ios, ReportPath.DyingProcess, true, HandlerThread.NoProducer,
            TimeSpan.Zero, null, false, EditDelivery.NotApplicable, false,
            "Never true today: there is no producer. If one appears, do not round-trip."),
    };

    public static ReportHandlerPolicyRow Get(NativePlatform platform, ReportPath path)
    {
        foreach (var row in Rows)
        {
            if (row.Platform == platform && row.Path == path)
            {
                return row;
            }
        }
        throw new ArgumentOutOfRangeException(nameof(path), "No policy row for this path.");
    }

    /// <summary>
    /// The decision an adapter makes: forward to managed code only when the SDK will wait or the edit can still land
    /// (8.4.7), and never while the process is terminating (8.1.1).
    /// </summary>
    public static bool ShouldRoundTripToManaged(NativePlatform platform, ReportPath path, bool isTerminating)
    {
        // Runs on a native callback thread: an unmapped path never round-trips and must not throw.
        if (isTerminating) return false;
        foreach (var row in Rows)
        {
            if (row.Platform == platform && row.Path == path) return row.RoundTripToManaged;
        }
        return false;
    }

    /// <summary>
    /// Android: classify by the calling thread's name. Live and bounded are distinguished only by name (8.4.7); an
    /// unknown name returns null and the caller must complete natively.
    /// </summary>
    public static ReportPath? ClassifyAndroidThread(string? threadName)
    {
        if (string.Equals(threadName, AndroidLiveThreadName, StringComparison.Ordinal))
        {
            return ReportPath.Live; // live and recovered-on-live-thread share the same row values
        }
        if (string.Equals(threadName, AndroidBoundedThreadName, StringComparison.Ordinal))
        {
            return ReportPath.EarlyCrashRecovery;
        }
        return null;
    }
}
