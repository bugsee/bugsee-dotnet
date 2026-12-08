using System;
using System.Threading;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>
    /// What the global hooks do with what they observe (plan F4). Everything runs inline on the observing thread (the
    /// process may be dying; nothing is posted and nothing waits) and nothing escapes into the runtime's event.
    /// <list type="bullet">
    /// <item>AppDomain unhandled: record as a crash, then, when the process is terminating AND a record was attempted
    /// with the SDK running, abort it ourselves. CoreCLR restores its startup-time SIGABRT handler before aborting
    /// (dotnet/runtime#137726), so a reporter that started later never sees the signal. The abort still happens when the
    /// record itself failed. It does NOT happen when the SDK is not running (not launched, launch failed, stopped), when
    /// the state cannot be read, or when the object is not an exception: nothing was recorded, and on Android the event is
    /// raised inside the Java uncaught-exception chain, so an abort there would skip the platform default handler and any
    /// other crash reporter for no gain. The runtime ends the process as it would have.
    /// The abort itself pre-empts what would have run after this handler: later <c>UnhandledException</c> subscribers and, on Android, the rest of the
    /// Java uncaught-exception chain when the event was raised inside it. The app opts out with <see cref="BugseeExceptionHandlers.DoNotAbort"/> (the installer supplies the
    /// switch, read per exception): the exception is still recorded, the process is not aborted by us, and the runtime ends it as usual.</item>
    /// <item>Platform unhandled: record only. The AppDomain hook (or the runtime) ends the process.</item>
    /// <item>Unobserved task: an error report; the task is not marked observed and nothing is aborted.</item>
    /// <item>One exception object is recorded once per kind however many hooks see it.</item>
    /// </list>
    /// </summary>
    internal sealed class ExceptionHookRouter : IExceptionHookSink
    {
        private readonly ExceptionService _service;
        private readonly INativeExceptions _native;
        private readonly Func<bool> _abortAfterRecord;
        private int _aborted;

        public ExceptionHookRouter(ExceptionService service, INativeExceptions native, Func<bool>? abortAfterRecord = null)
        {
            _service = service;
            _native = native;
            _abortAfterRecord = abortAfterRecord ?? (() => true);
        }

        public void OnAppDomainUnhandled(object? exceptionObject, bool isTerminating)
        {
            Guard.Run(() =>
            {
                var observed = exceptionObject as Exception;
                var attempted = observed != null && RecordUnhandled(observed, isTerminating);
                if (isTerminating && attempted && AbortWanted())
                {
                    AbortOnce();
                }
            }, "OnAppDomainUnhandled");
        }

        public void OnUnobservedTask(AggregateException exception)
        {
            Guard.Run(() =>
            {
                if (exception == null || !_native.IsRunning)
                {
                    return;
                }
                _ = _service.ReportHandledAsync(exception, null, automatic: true);
            }, "OnUnobservedTask");
        }

        public void OnPlatformUnhandled(Exception exception, bool isTerminating)
        {
            Guard.Run(() =>
            {
                if (exception != null)
                {
                    RecordUnhandled(exception, isTerminating);
                }
            }, "OnPlatformUnhandled");
        }

        // A failure here is warned about and swallowed so the abort that follows (when a record was attempted) is never skipped.
        // True only when the SDK was running and a record was handed to it; an unreadable state counts as not running.
        private bool RecordUnhandled(Exception exception, bool terminating)
        {
            var attempted = false;
            Guard.Run(() =>
            {
                if (_native.IsRunning)
                {
                    attempted = true;
                    _ = _service.ReportUnhandledAsync(exception, terminating, automatic: true);
                }
            }, "RecordUnhandled");
            return attempted;
        }

        // The opt-out (BugseeExceptionHandlers.DoNotAbort) is read when the exception arrives; a failing read keeps the default (abort).
        private bool AbortWanted()
        {
            try
            {
                return _abortAfterRecord();
            }
            catch (Exception error)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("AbortOption", error));
                return true;
            }
        }

        private void AbortOnce()
        {
            if (Interlocked.Exchange(ref _aborted, 1) != 0)
            {
                return;
            }
            try
            {
                _native.Terminator.Abort();
            }
            catch (Exception error)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("Abort", error));
            }
        }
    }
}
