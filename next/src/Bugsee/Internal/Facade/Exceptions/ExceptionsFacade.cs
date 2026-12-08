using System;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>What the public members of the exceptions area call: argument rules and the neutral-platform note, then the service.</summary>
    internal static class ExceptionsFacade
    {
        public static Task<bool> ReportHandledAsync(FacadeRuntime runtime, Exception? exception, string? domain)
        {
            if (exception == null)
            {
                Guard.InvalidArgument("exception", nameof(Bugsee.LogException));
                return Task.FromResult(false);
            }
            if (!CanRecord(runtime, nameof(Bugsee.LogException)))
            {
                return Task.FromResult(false);
            }
            return runtime.ExceptionService.ReportHandledAsync(exception, domain);
        }

        public static Task<bool> ReportUnhandledAsync(FacadeRuntime runtime, Exception? exception)
        {
            if (exception == null)
            {
                Guard.InvalidArgument("exception", nameof(Bugsee.LogUnhandledException));
                return Task.FromResult(false);
            }
            if (!CanRecord(runtime, nameof(Bugsee.LogUnhandledException)))
            {
                return Task.FromResult(false);
            }
            return runtime.ExceptionService.ReportUnhandledAsync(exception);
        }

        public static void Assert(FacadeRuntime runtime, bool condition, string? description, string? location)
        {
            if (condition || !CanRecord(runtime, nameof(Bugsee.Assert)))
            {
                return;
            }
            runtime.ExceptionService.Assert(condition, description, location);
        }

        // False (and the one neutral-platform warning) when there is nothing to record into: no native SDK, or not launched.
        private static bool CanRecord(FacadeRuntime runtime, string member)
        {
            if (runtime.Recording.Refuse() || !runtime.Exceptions.IsRunning)
            {
                runtime.NoteDropped(member);
                return false;
            }
            return true;
        }

        public static void Install(FacadeRuntime runtime, BugseeExceptionHandlers which)
        {
            if ((which & ~(BugseeExceptionHandlers.All | BugseeExceptionHandlers.DoNotAbort)) != 0)
            {
                Guard.InvalidArgument("which", nameof(Bugsee.InstallExceptionHandlers));
                return;
            }
            runtime.NoteDropped(nameof(Bugsee.InstallExceptionHandlers));
            runtime.ExceptionHandlers.Install(which);
        }

        public static void Uninstall(FacadeRuntime runtime) => runtime.ExceptionHandlers.Uninstall();

        public static bool GetHandleTaskExceptions(FacadeRuntime runtime) => runtime.ExceptionHandlers.UnobservedTaskInstalled;

        public static void SetHandleTaskExceptions(FacadeRuntime runtime, bool value) => runtime.ExceptionHandlers.SetUnobservedTask(value);
    }
}
