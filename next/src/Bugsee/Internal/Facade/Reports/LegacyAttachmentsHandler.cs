using System.Threading;
using System.Threading.Tasks;

namespace BugseePlugin.Internal.Facade.Reports
{
    /// <summary>SKELETON (red).</summary>
    internal sealed class LegacyAttachmentsHandler : IBugseeReportHandler
    {
        public LegacyAttachmentsHandler(BugseeAttachmentsHandler handler)
        {
        }

        public ValueTask OnBeforeReportCreatedAsync(IBugseeReportProxy report, CancellationToken cancellationToken) => default;

        public ValueTask OnAfterReportCreatedAsync(IBugseeReportProxy report, CancellationToken cancellationToken) => default;
    }
}
