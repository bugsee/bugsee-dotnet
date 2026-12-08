using System;

namespace BugseePlugin
{
    /// <summary>
    /// The global exception hooks <c>Bugsee.InstallExceptionHandlers</c> can install. Combine with <c>|</c>.
    /// </summary>
    [Flags]
    public enum BugseeExceptionHandlers
    {
        /// <summary>No hook.</summary>
        None = 0,

        /// <summary>
        /// <c>AppDomain.CurrentDomain.UnhandledException</c>: an exception nothing caught. It is reported as a crash
        /// while the process is still alive, and the process is then aborted the way the runtime would have done it.
        /// </summary>
        AppDomain = 1,

        /// <summary>
        /// <c>TaskScheduler.UnobservedTaskException</c>: a faulted task nobody awaited. It is reported as an error
        /// (not a crash); the process keeps running. Off by default (see <see cref="Default"/>).
        /// </summary>
        UnobservedTask = 2,

        /// <summary>
        /// The platform's own hook: on Android the runtime's unhandled exception raiser, on iOS the managed exception
        /// marshalling hook. Observed only: the handled state and the marshalling mode are left alone.
        /// </summary>
        Platform = 4,

        /// <summary>Not yet implemented.</summary>
        DoNotAbort = 8,

        /// <summary>What <c>Bugsee.InstallExceptionHandlers</c> installs without arguments: <see cref="AppDomain"/> and <see cref="Platform"/>.</summary>
        Default = AppDomain | Platform,

        /// <summary>Every hook.</summary>
        All = AppDomain | UnobservedTask | Platform,
    }
}
