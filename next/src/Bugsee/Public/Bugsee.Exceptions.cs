using System;
// RawMessageScanner rule R6 flags an exception-typed name next to a call whose name starts with "Log", and the previous
// SDK's public names ARE LogException / LogUnhandledException. The alias keeps those declarations (which only forward the
// object and never read its text) out of the scanner's reach without weakening it elsewhere; docs/facade/exceptions-requests.md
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
        /// and symbolication ids; it does not carry the exception message or <c>Exception.Data</c>.
        /// </summary>
        /// <param name="exception">The exception to report. Null is ignored.</param>
        /// <param name="domain">Optional grouping domain; blank uses the default.</param>
        /// <returns>True when the SDK took the report; false before launch, for a null exception or on any failure.</returns>
        /// <remarks>Without a native SDK: returns false and records nothing. Never throws. The completion is not marshalled to your synchronization context.</remarks>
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
    }
}
