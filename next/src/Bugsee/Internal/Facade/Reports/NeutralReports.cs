using System;

namespace BugseePlugin.Internal.Facade.Reports
{
    /// <summary>Plain net8.0 (design rule 9): reports are dropped, creation answers null, hooks are never invoked.</summary>
    internal sealed class NeutralReports : INativeReports
    {
        public static NeutralReports Instance { get; } = new NeutralReports();

        public bool IsRunning => false;

        public bool ShowReportDialog(ReportRequest request) => false;

        public bool Upload(ReportRequest request) => false;

        public void CreateReport(Action<NativeExtendedReport?> callback) => callback(null);

        public bool UploadReport(object handle, ExtendedReportData data) => false;

        public void SetHookSink(INativeReportHookSink? sink)
        {
        }
    }
}
