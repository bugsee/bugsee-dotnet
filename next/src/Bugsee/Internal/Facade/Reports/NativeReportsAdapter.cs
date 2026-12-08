using System;
using System.Collections.Generic;
using System.Threading;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;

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
        public static bool Apply(IExtendedReportWriter writer, ExtendedReportData data)
        {
            var failed = 0;
            void Step(Action step)
            {
                try
                {
                    step();
                }
                catch (Exception error)
                {
                    failed++;
                    FacadeDiagnostics.Warn(SafeError.Describe("Upload: a report field", error));
                }
            }

            if (data.Summary != null)
            {
                Step(() => writer.SetSummary(data.Summary));
            }
            if (data.Description != null)
            {
                Step(() => writer.SetDescription(data.Description));
            }
            if (data.Severity.HasValue)
            {
                Step(() => writer.SetSeverity(data.Severity.Value));
            }
            Step(() => writer.SetLabels(data.Labels));
            Step(() =>
            {
                writer.ClearAttributes();
                var rejected = 0;
                foreach (var pair in data.Attributes)
                {
                    if (!writer.SetAttribute(pair.Key, pair.Value))
                    {
                        rejected++;
                    }
                }
                if (rejected > 0)
                {
                    FacadeDiagnostics.Warn("Upload: " + rejected + " attribute(s) were not accepted by the SDK.");
                }
            });

            var refused = 0;
            foreach (var attachment in data.Attachments)
            {
                Step(() =>
                {
                    if (!writer.AddAttachment(attachment))
                    {
                        refused++;
                        return;
                    }
                    attachment.Reservation?.Commit(); // the SDK took the snapshot over
                });
            }
            if (refused > 0)
            {
                FacadeDiagnostics.Warn("Upload: " + refused + " attachment(s) were refused by the SDK.");
            }

            if (data.ScreenshotData != null)
            {
                Step(() => writer.SetScreenshot(data.ScreenshotData));
            }

            var uploadFailed = false;
            try
            {
                writer.Upload();
            }
            catch (Exception error)
            {
                uploadFailed = true;
                FacadeDiagnostics.Warn(SafeError.Describe("Upload", error));
            }
            if (failed > 0 && !uploadFailed)
            {
                FacadeDiagnostics.Warn("Upload: " + failed + " report field(s) could not be written; the rest was uploaded.");
            }
            return !uploadFailed;
        }
    }

    /// <summary>
    /// The shared <see cref="INativeReports"/> over a platform's <see cref="IReportsNativeApi"/>: argument normalisation, the
    /// default severity of a platform that needs one, exactly-once creation callback and never-throwing conversions.
    /// </summary>
    internal sealed class NativeReportsAdapter : INativeReports
    {
        private readonly IReportsNativeApi _api;
        private readonly int? _defaultSeverity;

        public NativeReportsAdapter(IReportsNativeApi api, int? defaultSeverity = null)
        {
            _api = api;
            _defaultSeverity = defaultSeverity;
        }

        public bool IsRunning => _api.IsLaunched;

        public bool ShowReportDialog(ReportRequest request)
        {
            try
            {
                _api.ShowDialog(NullIfEmpty(request.Summary), NullIfEmpty(request.Description), request.Severity ?? _defaultSeverity, NullIfNone(request.Labels));
                return true;
            }
            catch (Exception error)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("ShowReport", error));
                return false;
            }
        }

        public bool Upload(ReportRequest request)
        {
            try
            {
                _api.Upload(request.Summary, request.Description, request.Severity ?? _defaultSeverity, NullIfNone(request.Labels));
                return true;
            }
            catch (Exception error)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("Upload", error));
                return false;
            }
        }

        public void CreateReport(Action<NativeExtendedReport?> callback)
        {
            var delivered = 0;
            _api.Create(handle =>
            {
                if (Interlocked.Exchange(ref delivered, 1) != 0)
                {
                    return;
                }
                NativeExtendedReport? report = null;
                if (handle != null)
                {
                    try
                    {
                        report = new NativeExtendedReport(handle, _api.Read(handle));
                    }
                    catch (Exception error)
                    {
                        FacadeDiagnostics.Warn(SafeError.Describe("CreateReport", error));
                    }
                }
                callback(report);
            });
        }

        public bool UploadReport(object handle, ExtendedReportData data)
        {
            try
            {
                return ExtendedReportApplier.Apply(_api.Writer(handle), data);
            }
            catch (Exception error)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("Upload", error));
                return false;
            }
        }

        public void SetHookSink(INativeReportHookSink? sink) => _api.SetHookSink(sink);

        private static string? NullIfEmpty(string? text) => string.IsNullOrEmpty(text) ? null : text;

        private static IReadOnlyList<string>? NullIfNone(IReadOnlyList<string>? labels) => labels == null || labels.Count == 0 ? null : labels;
    }
}
