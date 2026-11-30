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
    /// <item>AppDomain unhandled: record as a crash, then, when the process is terminating, abort it ourselves. CoreCLR
    /// restores its startup-time SIGABRT handler before aborting (dotnet/runtime#137726), so a reporter that started later
    /// never sees the signal; Mono's host aborts anyway. The abort happens even when recording failed or the SDK is not
    /// running: the process dies exactly as it would have.</item>
    /// <item>Platform unhandled: record only. The AppDomain hook (or the runtime) ends the process.</item>
    /// <item>Unobserved task: an error report; the task is not marked observed and nothing is aborted.</item>
    /// <item>One exception object is recorded once per kind however many hooks see it.</item>
    /// </list>
    /// </summary>
    internal sealed class ExceptionHookRouter : IExceptionHookSink
    {
        private readonly ExceptionService _service;
        private readonly INativeExceptions _native;
        private int _aborted;

        public ExceptionHookRouter(ExceptionService service, INativeExceptions native)
        {
            _service = service;
            _native = native;
        }

        public void OnAppDomainUnhandled(object? exceptionObject, bool isTerminating)
        {
            Guard.Run(() =>
            {
                var observed = exceptionObject as Exception;
                if (observed != null)
                {
                    RecordUnhandled(observed, isTerminating);
                }
                if (isTerminating)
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

        // A failure here is warned about and swallowed so the abort that follows is never skipped.
        private void RecordUnhandled(Exception exception, bool terminating)
        {
            Guard.Run(() =>
            {
                if (_native.IsRunning)
                {
                    _ = _service.ReportUnhandledAsync(exception, terminating, automatic: true);
                }
            }, "RecordUnhandled");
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
