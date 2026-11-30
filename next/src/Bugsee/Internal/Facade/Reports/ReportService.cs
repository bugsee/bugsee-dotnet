using System;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Reports;

namespace BugseePlugin.Internal.Facade.Reports
{
    /// <summary>The managed logic of the reports area over its seam. SKELETON (red).</summary>
    internal sealed class ReportService
    {
        public static readonly TimeSpan DefaultCreateDeadline = TimeSpan.FromSeconds(10);

        public ReportService(INativeReports native, IDeadlineScheduler? scheduler = null, TimeSpan? createDeadline = null)
        {
        }

        public bool Show(ReportRequest request) => false;

        public bool Upload(ReportRequest request) => false;

        public void Create(Action<IBugseeExtendedReport?> callback)
        {
        }

        public Task<IBugseeExtendedReport?> CreateAsync(TimeSpan? timeout, CancellationToken cancellationToken) => Task.FromResult<IBugseeExtendedReport?>(null);

        public bool UploadExtended(ExtendedReport report) => false;
    }
}
