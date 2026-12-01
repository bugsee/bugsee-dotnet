using System.Threading;
using System.Threading.Tasks;

namespace BugseePlugin
{
    /// <summary>
    /// Hooks into report creation (register with <see cref="Bugsee.SetReportHandler"/>). Both methods are given a
    /// <see cref="CancellationToken"/> that fires at the SDK's deadline; the SDK is released at the latest then, whatever the
    /// task does. They are never called for a report of a dying process (an uncaught crash on Android) and may run on an SDK
    /// thread: on iOS live reports on the main thread, so do not block. A task that throws or is canceled is dropped and the
    /// report continues unchanged.
    /// </summary>
    public interface IBugseeReportHandler
    {
        /// <summary>Called before the report is created. At most once per report, and it may be skipped.</summary>
        /// <param name="report">The report to edit.</param>
        /// <param name="cancellationToken">Fires at the SDK's deadline.</param>
        ValueTask OnBeforeReportCreatedAsync(IBugseeReportProxy report, CancellationToken cancellationToken);

        /// <summary>Called after the report was created. At least once per report: make the edits idempotent.</summary>
        /// <param name="report">The report to edit.</param>
        /// <param name="cancellationToken">Fires at the SDK's deadline.</param>
        ValueTask OnAfterReportCreatedAsync(IBugseeReportProxy report, CancellationToken cancellationToken);
    }
}
