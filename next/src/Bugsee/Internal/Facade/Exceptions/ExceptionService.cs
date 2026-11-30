using System;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Reports;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>
    /// The managed logic of the exceptions area over its seam: builds the payload, sends it, and turns the native
    /// completion into a task that is settled exactly once (<see cref="CompletionGate"/>) and never faulted. It never posts
    /// work: the native call is made inline on the caller's thread.
    /// </summary>
    internal sealed class ExceptionService
    {
        public const string DefaultDomain = "DotNet";

        public static readonly TimeSpan DefaultDeadline = TimeSpan.FromSeconds(10);

        private readonly INativeExceptions _native;
        private readonly IDeadlineScheduler? _scheduler;
        private readonly TimeSpan _deadline;

        public ExceptionService(INativeExceptions native, IDeadlineScheduler? scheduler = null, TimeSpan? deadline = null)
        {
            _native = native;
            _scheduler = scheduler;
            _deadline = deadline ?? DefaultDeadline;
        }

        /// <summary>One incident, one report: what the automatic hooks consult and the explicit calls fill.</summary>
        public IncidentRegistry Incidents { get; } = new IncidentRegistry();

        /// <param name="exception">The exception.</param>
        /// <param name="domain">Grouping domain; blank uses the default.</param>
        /// <param name="automatic">A hook is reporting: an exception already reported as handled is skipped (one incident, one report).</param>
        public Task<bool> ReportHandledAsync(Exception exception, string? domain, bool automatic = false)
        {
            if (!Incidents.TryMark(exception, IncidentKind.Handled) && automatic)
            {
                return Task.FromResult(false);
            }
            var payload = ExceptionPayloadBuilder.Build(exception);
            var target = string.IsNullOrWhiteSpace(domain) ? DefaultDomain : domain!;
            return Send(completion => _native.LogException(payload, target, 0, completion), "LogException");
        }

        /// <param name="exception">The exception.</param>
        /// <param name="terminating">The process is dying: the native call must persist before it returns.</param>
        /// <param name="automatic">A hook is reporting: an exception already reported as unhandled is skipped.</param>
        public Task<bool> ReportUnhandledAsync(Exception exception, bool terminating = false, bool automatic = false)
        {
            if (!Incidents.TryMark(exception, IncidentKind.Unhandled) && automatic)
            {
                return Task.FromResult(false);
            }
            var payload = ExceptionPayloadBuilder.Build(exception);
            return Send(completion => _native.LogUnhandledException(payload, terminating, completion), "LogUnhandledException");
        }

        public void Assert(bool condition, string? description, string? location)
        {
            if (condition)
            {
                return;
            }

            BugseeAssertionException carrier;
            try
            {
                // Thrown and caught only to give the report the app's current stack.
                throw new BugseeAssertionException();
            }
            catch (BugseeAssertionException thrown)
            {
                carrier = thrown;
            }

            var reason = string.IsNullOrEmpty(location) ? description ?? "" : string.IsNullOrEmpty(description) ? location! : description + " | " + location;
            var payload = ExceptionPayloadBuilder.Build(carrier, reason);
            _ = Send(completion => _native.LogException(payload, DefaultDomain, 0, completion), "Assert");
        }

        private Task<bool> Send(Action<Action<bool>> start, string member)
        {
            var source = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var answer = 0;
            var gate = new CompletionGate(() => source.TrySetResult(Volatile.Read(ref answer) == 1), _scheduler, _deadline);
            try
            {
                start(ok =>
                {
                    Volatile.Write(ref answer, ok ? 1 : 0);
                    gate.Complete();
                });
            }
            catch (Exception error)
            {
                FacadeDiagnostics.Warn(SafeError.Describe(member, error));
                gate.Fault();
            }
            return source.Task;
        }
    }
}
