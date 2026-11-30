using System;
using BugseePlugin.Internal.Reports;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Reports
{
    /// <summary>SKELETON (red): does nothing.</summary>
    internal sealed class ReportHookRunner : INativeReportHookSink
    {
        public ReportHookRunner(Func<NativePlatform?> platform, IDeadlineScheduler? scheduler = null, ReportDeliveryGuard? guard = null)
        {
        }

        public IBugseeReportHandler? Handler { get; set; }

        public void OnBefore(INativeReportProxy report, ReportHookContext context, Action complete)
        {
        }

        public void OnAfter(INativeReportProxy report, ReportHookContext context, Action complete)
        {
        }
    }
}
