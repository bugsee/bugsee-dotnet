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
        /// while the process is still alive, and the process is then ended by Bugsee calling libc <c>abort()</c> from inside the
        /// event (later subscribers of the event and, on Android, the rest of the Java uncaught chain do not run). Add
        /// <see cref="DoNotAbort"/> to keep the report and skip that abort.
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

        /// <summary>
        /// A modifier, not a hook: with it the <see cref="AppDomain"/> hook records an unhandled terminating exception as a
        /// crash and then returns, instead of ending the process itself with libc <c>abort()</c>. Later
        /// <c>AppDomain.UnhandledException</c> subscribers run, on Android the rest of the Java uncaught-exception chain
        /// (platform default handler, other reporters) runs, and the runtime ends the process as it would have without
        /// Bugsee. The trade-off: a crash reporter that starts after the CLR (for example a native signal-based one) may not see the
        /// SIGABRT, because the CLR restores its own handler before it aborts (dotnet/runtime#137726); that is the reason the abort
        /// is the default. It is additive like every flag and is forgotten by <c>UninstallExceptionHandlers</c>. It is not part
        /// of <see cref="Default"/> or <see cref="All"/>; it does nothing on its own and does not install any hook.
        /// </summary>
        DoNotAbort = 8,

        /// <summary>What <c>Bugsee.InstallExceptionHandlers</c> installs without arguments: <see cref="AppDomain"/> and <see cref="Platform"/>.</summary>
        Default = AppDomain | Platform,

        /// <summary>Every hook.</summary>
        All = AppDomain | UnobservedTask | Platform,
    }
}
