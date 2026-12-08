using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BugseePlugin.Internal.Reports;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Adapters.Ios
{
    /// <summary>
    /// What the customer-facing layer plugs in (the facade phase): one hook for both report callbacks. The hook MUST call
    /// <c>complete</c>; if it does not (or throws, or is too slow) the router completes natively on its own.
    /// </summary>
    internal interface IIosReportHook
    {
        void OnBefore(IosReportProxy report, Action complete);

        void OnAfter(IosReportProxy report, Action complete);
    }

    /// <summary>
    /// A report as a managed handler edits it (workbook 8.3, 8.4) over <see cref="IIosReportNative"/>: severity crosses as the
    /// native value 1..5 and is validated before it crosses (the iOS setter ignores anything else silently), labels are set
    /// by one atomic replace, attachments are limited to 5 per report and 3 MB each by the wrapper (the iOS SDK 7.2.0 enforces
    /// the same limits itself and drops a refused one with a console line; 7.1.0 had neither). A refusal is a result (<c>false</c>), never an exception.
    /// </summary>
    internal sealed class IosReportProxy
    {
        private readonly IIosReportNative _native;
        private readonly AttachmentLimiter _limiter;

        private readonly string _snapshotDirectory;

        public IosReportProxy(IIosReportNative native, string? snapshotDirectory = null)
        {
            _snapshotDirectory = snapshotDirectory ?? Path.GetTempPath();
            _native = native ?? throw new ArgumentNullException(nameof(native));
            _limiter = new AttachmentLimiter(Math.Max(0, native.AttachmentCount));
        }

        /// <summary>True for a live report (the SDK waits for the completion), false for a recovered one (see <see cref="IIosReportNative.CompletionAwaited"/>).</summary>
        public bool CompletionAwaited => _native.CompletionAwaited;
        public string ReportId => _native.ReportId;
        public string ReportType => _native.ReportType;

        public string? Summary { get => _native.Summary; set => _native.Summary = value; }
        public string? Description { get => _native.Description; set => _native.Description = value; }
        public string? Email { get => _native.Email; set => _native.Email = value; }

        /// <summary>The severity 1..5, or null when the report never had one (the native 0).</summary>
        public int? Severity
        {
            get => SeverityRules.FromNative(NativePlatform.Ios, _native.Severity);
            set
            {
                if (value.HasValue) _native.Severity = SeverityRules.ToNative(NativePlatform.Ios, value.Value);
            }
        }

        public void SetLabels(IEnumerable<string?> labels) => ReportCollections.SetLabels(_native, labels);

        public void ClearLabels() => _native.ClearLabels();

        public bool AddAttachmentFile(string path, string name, string? mimeType = null, bool move = false)
        {
            // The limiter copies the file into a snapshot this wrapper owns; the SDK takes the snapshot over (move: true) and
            // an uncommitted reservation deletes it. The caller's own file is only removed when they asked for a move.
            using var reservation = _limiter.TryReserveFile(path, _snapshotDirectory, out _);
            if (reservation == null) return false;
            if (!_native.AddAttachmentFromFile(reservation.Path ?? path, name, mimeType, move: true)) return false;
            reservation.Commit();
            if (move) AttachmentLimiter.DeleteQuietly(path);
            return true;
        }

        public bool AddAttachmentBytes(byte[] data, string name, string? mimeType = null)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            using var reservation = _limiter.TryReserve(data.LongLength, out _);
            if (reservation == null) return false;
            if (!_native.AddAttachmentFromBytes(data, name, mimeType)) return false;
            reservation.Commit();
            return true;
        }
    }

    /// <summary>
    /// The iOS half of workbook Part 8 over the glue's report hooks.
    /// <list type="bullet">
    /// <item>The completion is ALWAYS called, exactly once (<see cref="CompletionGate"/>): no hook, hook returns without
    /// completing past the deadline, hook throws, duplicate delivery. The deadline is 90 % of the policy budget of the path
    /// (30 s live, 3 s recovered), so the SDK is released just before it gives up.</item>
    /// <item>The path is told by the thread: the SDK runs live handlers on main and recovered ones off main
    /// (<see cref="ReportHandlerPolicy"/>). Nothing here ever blocks a thread.</item>
    /// <item><c>isTerminating</c> never reaches managed code: the glue completes it natively and does not forward
    /// (workbook 8.1.1), and the policy decision below is hard-wired to "not terminating" for exactly that reason. If the glue
    /// ever forwarded one, the answer would still be "no round trip" (<see cref="ReportHandlerPolicy.ShouldRoundTripToManaged"/>).</item>
    /// <item>onAfter is at least once (8.2.2), so a repeated delivery of the same report id does not run the hook again;
    /// onBefore is at most once and has no such guard.</item>
    /// </list>
    /// </summary>
    internal sealed class IosReportHandlerRouter
    {
        /// <summary>Fraction of the policy budget after which the router completes on its own.</summary>
        public const double DeadlineFraction = 0.9;

        private readonly IDeadlineScheduler _scheduler;
        private readonly ReportDeliveryGuard _guard;
        private IIosReportHook? _hook;
        private long _completedWithoutHook;
        private long _faulted;
        private long _duplicates;

        public IosReportHandlerRouter(IDeadlineScheduler? scheduler = null, ReportDeliveryGuard? guard = null)
        {
            _scheduler = scheduler ?? new TimerDeadlineScheduler();
            _guard = guard ?? new ReportDeliveryGuard();
        }

        public void SetHook(IIosReportHook? hook) => Volatile.Write(ref _hook, hook);

        public long CompletedWithoutHookCount => Interlocked.Read(ref _completedWithoutHook);
        public long FaultedCount => Interlocked.Read(ref _faulted);
        public long DuplicateAfterCount => Interlocked.Read(ref _duplicates);

        public static TimeSpan DeadlineFor(ReportPath path)
        {
            var row = ReportHandlerPolicy.Get(NativePlatform.Ios, path);
            return TimeSpan.FromTicks((long)(row.PerHandlerBudget.Ticks * DeadlineFraction));
        }

        private static bool SafeAwaited(IIosReportNative report)
        {
            try { return report.CompletionAwaited; }
            catch (Exception) { return false; }
        }

        public void HandleBefore(IIosReportNative report, Action completion) => Handle(false, report, completion);

        public void HandleAfter(IIosReportNative report, Action completion) => Handle(true, report, completion);

        private void Handle(bool after, IIosReportNative report, Action completion)
        {
            if (completion == null) throw new ArgumentNullException(nameof(completion));

            // iOS 7.2.0: never main; the SDK's own signal decides. A report we cannot ask (null) completes natively below.
            var path = report != null && SafeAwaited(report) ? ReportPath.Live : ReportPath.Recovered;
            // isTerminating is never forwarded by the glue (see summary): false here is a fact, not a guess.
            var roundTrip = ReportHandlerPolicy.ShouldRoundTripToManaged(NativePlatform.Ios, path, isTerminating: false);
            var hook = Volatile.Read(ref _hook);
            if (!roundTrip || hook == null || report == null)
            {
                Interlocked.Increment(ref _completedWithoutHook);
                CompletionGate.Immediate(completion);
                return;
            }

            var gate = new CompletionGate(completion, _scheduler, DeadlineFor(path));
            gate.Run(() =>
            {
                if (!after)
                {
                    hook.OnBefore(new IosReportProxy(report), () => gate.Complete());
                    return;
                }

                var outcome = _guard.Run("after:" + report.ReportId, () => hook.OnAfter(new IosReportProxy(report), () => gate.Complete()));
                switch (outcome)
                {
                    case DeliveryOutcome.Applied:
                        break; // the hook completes (or the deadline does)
                    case DeliveryOutcome.Faulted:
                        gate.Fault(); // counted below, from the gate's reason
                        break;
                    default: // AlreadyApplied, InProgress
                        Interlocked.Increment(ref _duplicates);
                        gate.Complete();
                        break;
                }
            });
            if (gate.Reason == SettleReason.Faulted) Interlocked.Increment(ref _faulted);
        }
    }
}
