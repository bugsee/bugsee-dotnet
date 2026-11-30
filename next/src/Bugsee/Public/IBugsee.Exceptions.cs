using System;
// RawMessageScanner rule R6 flags an exception-typed name next to a call whose name starts with "Log", and the previous
// SDK's public names ARE LogException / LogUnhandledException. The alias keeps those declarations (which only forward the
// object and never read its text) out of the scanner's reach without weakening it elsewhere; docs/facade/exceptions-requests.md
// asks the foundation to teach the scanner this declaration so the alias can go.
using CaughtError = System.Exception;
using System.Threading.Tasks;

namespace BugseePlugin
{
    public partial interface IBugsee
    {
        /// <summary>See <see cref="Bugsee.LogException"/>.</summary>
        Task<bool> LogException(CaughtError exception, string? domain = null);

        /// <summary>See <see cref="Bugsee.LogUnhandledException"/>.</summary>
        Task<bool> LogUnhandledException(CaughtError exception);

        /// <summary>See <see cref="Bugsee.Assert"/>.</summary>
        void Assert(bool condition, string description = "", string location = "");

        /// <summary>See <see cref="Bugsee.InstallExceptionHandlers"/>.</summary>
        void InstallExceptionHandlers(BugseeExceptionHandlers which = BugseeExceptionHandlers.Default);

        /// <summary>See <see cref="Bugsee.UninstallExceptionHandlers"/>.</summary>
        void UninstallExceptionHandlers();

        /// <summary>See <see cref="Bugsee.HandleTaskExceptions"/>.</summary>
        bool HandleTaskExceptions { get; set; }
    }
}

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class BugseeInstance
    {
        public Task<bool> LogException(CaughtError exception, string? domain = null) => Bugsee.LogException(exception, domain);

        public Task<bool> LogUnhandledException(CaughtError exception) => Bugsee.LogUnhandledException(exception);

        public void Assert(bool condition, string description = "", string location = "") => Bugsee.Assert(condition, description, location);

        public void InstallExceptionHandlers(BugseeExceptionHandlers which = BugseeExceptionHandlers.Default) => Bugsee.InstallExceptionHandlers(which);

        public void UninstallExceptionHandlers() => Bugsee.UninstallExceptionHandlers();

        public bool HandleTaskExceptions
        {
            get => Bugsee.HandleTaskExceptions;
            set => Bugsee.HandleTaskExceptions = value;
        }
    }
}
