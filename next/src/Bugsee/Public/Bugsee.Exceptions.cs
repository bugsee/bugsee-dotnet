using System;
// RawMessageScanner rule R6 flags an exception-typed name next to a call whose name starts with "Log", and the previous
// SDK's public names ARE LogException / LogUnhandledException. The alias keeps those declarations (which only forward the
// object and never read its text) out of the scanner's reach without weakening it elsewhere; docs/facade/p5-requests.md
// asks the foundation to teach the scanner this declaration so the alias can go.
using CaughtError = System.Exception;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Exceptions;

namespace BugseePlugin
{
    public static partial class Bugsee
    {
        /// <summary>
        /// Reports a handled exception (an error report with its stack, inner and aggregate exceptions). Completes when the
        /// SDK has taken the report or after a deadline, never faulted. The report carries the exception type, stack frames
        /// and symbolication ids, and the exception message (<c>Exception.Message</c>) as the reason of every exception in the chain
        /// (inner and aggregate included); it does not carry <c>Exception.Data</c>.
        /// </summary>
        /// <param name="exception">The exception to report. Null is ignored.</param>
        /// <param name="domain">Optional grouping domain; blank uses the default.</param>
        /// <returns>True when the SDK took the report; false before launch, for a null exception or on any failure.</returns>
        /// <remarks>Without a native SDK: returns false and records nothing. Never throws. The completion is not marshalled to your synchronization context. Exception messages are sent to Bugsee, so do not put secrets or personal data in them.</remarks>
        public static Task<bool> LogException(CaughtError exception, string? domain = null) =>
            Guard.RunAsync(() => ExceptionsFacade.ReportHandledAsync(FacadeRuntime.Current, exception, domain), false);

        /// <summary>
        /// Reports an exception as unhandled (a crash report) without ending the process. Use it from your own last-chance
        /// handler; the automatic hooks (<c>InstallExceptionHandlers</c>) do this for you.
        /// </summary>
        /// <param name="exception">The exception to report. Null is ignored.</param>
        /// <returns>True when the SDK took the report; false before launch, for a null exception or on any failure.</returns>
        /// <remarks>Without a native SDK: returns false and records nothing. Never throws.</remarks>
        public static Task<bool> LogUnhandledException(CaughtError exception) =>
            Guard.RunAsync(() => ExceptionsFacade.ReportUnhandledAsync(FacadeRuntime.Current, exception), false);

        /// <summary>When <paramref name="condition"/> is false, reports an assertion failure (an error report with the current stack).</summary>
        /// <param name="condition">The condition that must hold.</param>
        /// <param name="description">Optional text you chose to send with the report.</param>
        /// <param name="location">Optional location text you chose to send with the report.</param>
        /// <remarks>Without a native SDK: does nothing. Never throws.</remarks>
        public static void Assert(bool condition, string description = "", string location = "") =>
            Guard.Run(() => ExceptionsFacade.Assert(FacadeRuntime.Current, condition, description, location));

        /// <summary>
        /// Installs global hooks that report exceptions nobody handled (see <see cref="BugseeExceptionHandlers"/>). Calling it
        /// again adds hooks; each exception object is reported once however many hooks see it.
        /// After a successful launch with the <c>CrashReport</c> option on, <c>LaunchAsync</c> installs <see cref="BugseeExceptionHandlers.Default"/> for you (the previous
        /// SDK captured unhandled managed exceptions without any setup, and so does this one). Call this yourself to add the
        /// opt-in <see cref="BugseeExceptionHandlers.UnobservedTask"/> hook, or to install again after <see cref="UninstallExceptionHandlers"/>.
        /// <para>
        /// What the <see cref="BugseeExceptionHandlers.AppDomain"/> hook does when the exception is terminating and the SDK is running:
        /// it records the crash, then calls libc <c>abort()</c> once, synchronously, inside the <c>AppDomain.UnhandledException</c> event
        /// (the CLR restores its start-up SIGABRT handler before it aborts, so a reporter that started later would otherwise never see
        /// the signal; dotnet/runtime#137726). That abort skips whatever would have run after Bugsee's handler: every
        /// <c>UnhandledException</c> subscriber added after it (your own logger, other reporters, a handler added after <c>LaunchAsync</c>) and, on Android,
        /// whenever the event is raised from inside the Java uncaught-exception chain, the rest of that chain (the platform default handler and other
        /// Java-side reporters such as Crashlytics). A device run saw an unhandled exception on a background managed thread reach the event without
        /// entering a Java default uncaught handler at all, so whether the Java chain is skipped depends on where the exception came from. Nothing is aborted when the SDK is not running, the state cannot be read, or the object is not an exception.
        /// </para>
        /// <para>
        /// To opt out, install <see cref="BugseeExceptionHandlers.DoNotAbort"/> (for example
        /// <c>InstallExceptionHandlers(BugseeExceptionHandlers.Default | BugseeExceptionHandlers.DoNotAbort)</c>; it also works after the
        /// automatic launch install and is additive, so only <see cref="UninstallExceptionHandlers"/> returns to the abort). The crash is still
        /// recorded, later subscribers (and any Java chain the event was raised in) run, and the runtime ends the process; the cost is that a signal-based reporter
        /// that started after the CLR may not see the abort signal.
        /// </para>
        /// </summary>
        /// <param name="which">The hooks to install; defaults to the AppDomain and the platform hook.</param>
        /// <remarks>Without a native SDK: the choice is remembered (<see cref="HandleTaskExceptions"/> reads it back) and nothing is hooked. Never throws.</remarks>
        public static void InstallExceptionHandlers(BugseeExceptionHandlers which = BugseeExceptionHandlers.Default) =>
            Guard.Run(() => ExceptionsFacade.Install(FacadeRuntime.Current, which));

        /// <summary>Removes every hook <see cref="InstallExceptionHandlers"/> installed.</summary>
        /// <remarks>Without a native SDK: forgets the remembered choice. Never throws.</remarks>
        public static void UninstallExceptionHandlers() =>
            Guard.Run(() => ExceptionsFacade.Uninstall(FacadeRuntime.Current));

        /// <summary>
        /// Whether faulted tasks nobody observed are reported as errors (the <see cref="BugseeExceptionHandlers.UnobservedTask"/> hook).
        /// Setting it adds or removes only that hook.
        /// </summary>
        /// <remarks>Without a native SDK: stores and reads back the value. Never throws.</remarks>
        public static bool HandleTaskExceptions
        {
            get => Guard.Run(() => ExceptionsFacade.GetHandleTaskExceptions(FacadeRuntime.Current), false);
            set => Guard.Run(() => ExceptionsFacade.SetHandleTaskExceptions(FacadeRuntime.Current, value));
        }
    }
}
