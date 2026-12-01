using System;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>
    /// The seam of the exceptions area (docs/facade/design-rules.md, "Seams"): what the facade needs from the native SDK to
    /// record a managed exception, in managed types. Phase (a) ships this interface, the neutral implementation and a fake;
    /// the Android and iOS implementations (phase b) are conversions only and are listed in docs/facade/p5-exceptions-reports.md.
    /// </summary>
    internal interface INativeExceptions
    {
        /// <summary>True while the native SDK is launched and can take a report.</summary>
        bool IsRunning { get; }

        /// <summary>
        /// Files a handled exception (an error report). <paramref name="completion"/> runs once with whether the SDK took
        /// it, inline or later from any thread. Android: <c>logException(carrier, domain, skipFrames)</c>.
        /// iOS: <c>logException:reason:domain:skipFrames:completion:</c>.
        /// </summary>
        void LogException(ManagedExceptionPayload payload, string domain, int skipFrames, Action<bool> completion);

        /// <summary>
        /// Files an unhandled exception (a crash report). With <paramref name="processIsTerminating"/> the process is about
        /// to die: the implementation must persist the report before it returns (nothing runs afterwards). It waits for nothing,
        /// except on a platform whose native call only reports completion (iOS), where <c>NativeExceptionsAdapter</c> waits at most 2 seconds for it. Android: <c>logUnhandledException</c>. iOS: <c>logUnhandledException:reason:completion:</c>.
        /// </summary>
        void LogUnhandledException(ManagedExceptionPayload payload, bool processIsTerminating, Action<bool> completion);

        /// <summary>The global hooks this platform offers.</summary>
        IExceptionHookSource Hooks { get; }

        /// <summary>How this platform ends the process after an unhandled managed exception was recorded.</summary>
        IProcessTerminator Terminator { get; }
    }

    /// <summary>Receives what the hooks observe. The implementation never throws.</summary>
    internal interface IExceptionHookSink
    {
        /// <summary><c>AppDomain.UnhandledException</c>; the object is usually an exception.</summary>
        void OnAppDomainUnhandled(object? exceptionObject, bool isTerminating);

        /// <summary><c>TaskScheduler.UnobservedTaskException</c>.</summary>
        void OnUnobservedTask(AggregateException exception);

        /// <summary>The platform hook (Android raiser, iOS marshalling): an unhandled exception, observed only.</summary>
        void OnPlatformUnhandled(Exception exception, bool isTerminating);
    }

    /// <summary>Subscribes the runtime and platform events to a sink; the one place that touches the events.</summary>
    internal interface IExceptionHookSource
    {
        /// <summary>Subscribes the events named by <paramref name="which"/> (detaching any earlier subscription first).</summary>
        void Attach(IExceptionHookSink sink, BugseeExceptionHandlers which);

        /// <summary>Unsubscribes everything; safe to call when nothing is attached.</summary>
        void Detach();
    }

    /// <summary>
    /// CoreCLR (.NET 11 iOS) restores the startup-time SIGABRT handler before it aborts (dotnet/runtime#137726), so a
    /// native reporter that started later never sees an unhandled managed exception: the facade records it itself and
    /// then calls libc <c>abort()</c> through this seam. On Mono the host aborts anyway and the call changes nothing.
    /// </summary>
    internal interface IProcessTerminator
    {
        /// <summary>Ends the process the way the runtime would have (SIGABRT). Does not return on a real device.</summary>
        void Abort();
    }
}
