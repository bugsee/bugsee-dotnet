using System;
using System.Threading;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>
    /// What a platform's exceptions binding offers, as plain managed calls (conversions only). Android: the Java carrier and
    /// <c>logException</c> / <c>logUnhandledException</c>, no completion. iOS: <c>logException:reason:domain:skipFrames:completion:</c>
    /// and <c>logUnhandledException:reason:completion:</c>, completion without a result.
    /// </summary>
    internal interface IExceptionsNativeApi
    {
        /// <summary>True while the native SDK is launched.</summary>
        bool IsLaunched { get; }

        /// <summary>
        /// True when the native call reports completion itself (iOS). False when it returns once the SDK has the report
        /// (Android): the adapter then completes after the call returns.
        /// </summary>
        bool CompletesNatively { get; }

        /// <summary>Files a handled exception. <paramref name="completion"/> is null when <see cref="CompletesNatively"/> is false.</summary>
        void LogHandled(ManagedExceptionPayload payload, string domain, int skipFrames, Action<bool>? completion);

        /// <summary>Files an unhandled exception. <paramref name="completion"/> is null when <see cref="CompletesNatively"/> is false.</summary>
        void LogUnhandled(ManagedExceptionPayload payload, Action<bool>? completion);
    }

    /// <summary>
    /// The shared <see cref="INativeExceptions"/> over a platform's <see cref="IExceptionsNativeApi"/>: the completion rules (a
    /// platform without a native completion completes after the call; for a dying process on a platform with a native completion,
    /// a bounded wait so the report is persisted before the process is aborted). The platform classes keep only the conversions.
    /// </summary>
    internal sealed class NativeExceptionsAdapter : INativeExceptions
    {
        /// <summary>The longest a dying process waits for the native completion (nothing else is waited for, ever).</summary>
        public static readonly TimeSpan DefaultTerminatingWait = TimeSpan.FromSeconds(2);

        private readonly IExceptionsNativeApi _native;
        private readonly TimeSpan _terminatingWait;

        public NativeExceptionsAdapter(IExceptionsNativeApi native, IExceptionHookSource hooks, IProcessTerminator terminator, TimeSpan? terminatingWait = null)
        {
            _native = native;
            Hooks = hooks;
            Terminator = terminator;
            _terminatingWait = terminatingWait ?? DefaultTerminatingWait;
        }

        public bool IsRunning => _native.IsLaunched;

        public IExceptionHookSource Hooks { get; }

        public IProcessTerminator Terminator { get; }

        public void LogException(ManagedExceptionPayload payload, string domain, int skipFrames, Action<bool> completion)
        {
            if (_native.CompletesNatively)
            {
                _native.LogHandled(payload, domain, skipFrames, completion);
                return;
            }
            _native.LogHandled(payload, domain, skipFrames, null);
            completion(true);
        }

        public void LogUnhandledException(ManagedExceptionPayload payload, bool processIsTerminating, Action<bool> completion)
        {
            if (!_native.CompletesNatively)
            {
                _native.LogUnhandled(payload, null);
                completion(true);
                return;
            }
            if (!processIsTerminating)
            {
                _native.LogUnhandled(payload, completion);
                return;
            }

            // A dying process: nothing runs after the abort, so give the SDK a bounded moment to finish persisting. The event is
            // not disposed: a late completion on a native thread would otherwise hit a disposed handle.
            var persisted = new ManualResetEvent(false);
            _native.LogUnhandled(payload, ok =>
            {
                try
                {
                    completion(ok);
                }
                finally
                {
                    persisted.Set();
                }
            });
            persisted.WaitOne(_terminatingWait);
        }
    }
}
