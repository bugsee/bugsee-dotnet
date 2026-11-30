using System;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Reports;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Reports
{
    /// <summary>
    /// Runs the app's <see cref="IBugseeReportHandler"/> for the native hooks, on top of the guards the wrapper layer
    /// already has: <see cref="ReportHandlerPolicy"/> decides whether the handler may be called at all (a dying process and
    /// unknown paths never reach it), <see cref="CompletionGate"/> settles the native completion exactly once with a
    /// deadline of 90 % of the path's budget, and <see cref="ReportDeliveryGuard"/> makes the at-least-once after hook
    /// idempotent per report id (a failed or timed-out attempt stays eligible for the retry). When the gate settles the
    /// report is sealed and the handler's token is cancelled. Nothing blocks; a synchronous handler completes inline.
    /// </summary>
    internal sealed class ReportHookRunner : INativeReportHookSink
    {
        /// <summary>Fraction of the policy budget after which the completion runs on its own (same as the iOS router).</summary>
        public const double DeadlineFraction = 0.9;

        private readonly Func<NativePlatform?> _platform;
        private readonly IDeadlineScheduler? _scheduler;
        private readonly ReportDeliveryGuard _guard;
        private IBugseeReportHandler? _handler;

        public ReportHookRunner(Func<NativePlatform?> platform, IDeadlineScheduler? scheduler = null, ReportDeliveryGuard? guard = null)
        {
            _platform = platform;
            _scheduler = scheduler;
            _guard = guard ?? new ReportDeliveryGuard();
        }

        public IBugseeReportHandler? Handler
        {
            get => Volatile.Read(ref _handler);
            set => Volatile.Write(ref _handler, value);
        }

        public void OnBefore(INativeReportProxy report, ReportHookContext context, Action complete) => Handle(false, report, context, complete);

        public void OnAfter(INativeReportProxy report, ReportHookContext context, Action complete) => Handle(true, report, context, complete);

        private void Handle(bool after, INativeReportProxy report, ReportHookContext context, Action complete)
        {
            var handler = Handler;
            NativePlatform? platform = null;
            try
            {
                platform = _platform();
            }
            catch (Exception)
            {
                // An unreadable platform means no round trip: the SDK is released at once.
            }

            if (handler == null || platform == null || report == null
                || !ReportHandlerPolicy.ShouldRoundTripToManaged(platform.Value, context.Path, context.IsTerminating))
            {
                CompletionGate.Immediate(complete);
                return;
            }

            ReportDeliveryGuard.DeliveryTicket? ticket = null;
            if (after)
            {
                string? id = null;
                try
                {
                    id = report.Id;
                }
                catch (Exception)
                {
                    // No id: no duplicate guard for this delivery.
                }
                if (!string.IsNullOrEmpty(id) && _guard.Begin(id!, out ticket) != DeliveryOutcome.Applied)
                {
                    CompletionGate.Immediate(complete);
                    return;
                }
            }

            var proxy = new ReportProxy(report);
            var cancellation = new CancellationTokenSource();
            CompletionGate? gate = null;
            var budget = ReportHandlerPolicy.Get(platform.Value, context.Path).PerHandlerBudget;
            gate = new CompletionGate(
                () =>
                {
                    // The reason is written before the completion runs: only a handler-driven completion counts as applied.
                    try
                    {
                        proxy.Seal();
                        if (gate!.Reason == SettleReason.Completed) ticket?.Succeed(); else ticket?.Abandon();
                    }
                    finally
                    {
                        // The app's token callbacks run inside Cancel and may throw: the native completion must run anyway.
                        try
                        {
                            cancellation.Cancel();
                        }
                        catch (Exception error)
                        {
                            FacadeDiagnostics.Warn(SafeError.Describe("Report handler cancellation", error));
                        }
                        finally
                        {
                            cancellation.Dispose();
                            complete();
                        }
                    }
                },
                _scheduler,
                TimeSpan.FromTicks((long)(budget.Ticks * DeadlineFraction)));
            _ = Run(handler, after, proxy, cancellation.Token, gate);
        }

        private static async Task Run(IBugseeReportHandler handler, bool after, ReportProxy proxy, CancellationToken token, CompletionGate gate)
        {
            ValueTask pending;
            try
            {
                pending = after ? handler.OnAfterReportCreatedAsync(proxy, token) : handler.OnBeforeReportCreatedAsync(proxy, token);
            }
            catch (Exception error)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("Report handler", error));
                gate.Fault();
                return;
            }

            try
            {
                await pending.ConfigureAwait(false);
                gate.Complete();
            }
            catch (OperationCanceledException)
            {
                gate.Fault();
            }
            catch (Exception error)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("Report handler", error));
                gate.Fault();
            }
        }
    }
}
