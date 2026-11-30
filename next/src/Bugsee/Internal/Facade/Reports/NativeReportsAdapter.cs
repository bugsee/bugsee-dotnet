using System;
using System.Collections.Generic;

namespace BugseePlugin.Internal.Facade.Reports
{
    /// <summary>
    /// What a platform's report binding offers, as plain managed calls (conversions only, no decisions): the report dialog and upload
    /// calls, the SDK's report creation, a reader and a writer for the native extended report behind an opaque handle, and the
    /// registration of the report hooks.
    /// </summary>
    internal interface IReportsNativeApi
    {
        bool IsLaunched { get; }

        void ShowDialog(string? summary, string? description, int? severity, IReadOnlyList<string>? labels);

        void Upload(string summary, string description, int? severity, IReadOnlyList<string>? labels);

        /// <summary>Creates a report; <paramref name="created"/> gets its handle, or null.</summary>
        void Create(Action<object?> created);

        /// <summary>The fields of the native report behind <paramref name="handle"/>.</summary>
        ExtendedReportData Read(object handle);

        /// <summary>A writer over the native report behind <paramref name="handle"/>.</summary>
        IExtendedReportWriter Writer(object handle);

        /// <summary>Registers (null removes) the sink for the before/after hooks.</summary>
        void SetHookSink(INativeReportHookSink? sink);
    }

    /// <summary>Edits one native extended report and uploads it.</summary>
    internal interface IExtendedReportWriter
    {
        void SetSummary(string? summary);

        void SetDescription(string? description);

        void SetSeverity(int severity);

        void SetLabels(IReadOnlyList<string> labels);

        void ClearAttributes();

        bool SetAttribute(string key, object value);

        bool AddAttachment(ReportAttachment attachment);

        void SetScreenshot(byte[] image);

        void Upload();
    }

    /// <summary>Applies the managed fields of an extended report to its native writer, then uploads. One failing step never stops the upload.</summary>
    internal static class ExtendedReportApplier
    {
        public static bool Apply(IExtendedReportWriter writer, ExtendedReportData data) => throw new NotImplementedException();
    }

    /// <summary>
    /// The shared <see cref="INativeReports"/> over a platform's <see cref="IReportsNativeApi"/>: argument normalisation, the
    /// default severity of a platform that needs one, exactly-once creation callback and never-throwing conversions.
    /// </summary>
    internal sealed class NativeReportsAdapter : INativeReports
    {
        public NativeReportsAdapter(IReportsNativeApi api, int? defaultSeverity = null)
        {
            throw new NotImplementedException();
        }

        public bool IsRunning => throw new NotImplementedException();

        public bool ShowReportDialog(ReportRequest request) => throw new NotImplementedException();

        public bool Upload(ReportRequest request) => throw new NotImplementedException();

        public void CreateReport(Action<NativeExtendedReport?> callback) => throw new NotImplementedException();

        public bool UploadReport(object handle, ExtendedReportData data) => throw new NotImplementedException();

        public void SetHookSink(INativeReportHookSink? sink) => throw new NotImplementedException();
    }
}
