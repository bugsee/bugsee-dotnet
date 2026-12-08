using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Reports;

namespace BugseePlugin.Internal.Facade.Reports
{
    /// <summary>A report to show or upload without a handle: what the app gave, already validated.</summary>
    internal sealed record ReportRequest(string Summary, string Description, int? Severity, IReadOnlyList<string> Labels);

    /// <summary>
    /// One attachment, resolved to a file path or to bytes, already within the limits. <paramref name="Move"/>: the path is a
    /// wrapper-owned snapshot the SDK takes over (Android passes it as <c>move</c>; iOS deletes it once its bytes were read).
    /// </summary>
    internal sealed record ReportAttachment(string Name, string? FileName, string? Path, byte[]? Data, bool Move = false)
    {
        /// <summary>The limiter's reservation behind a snapshot: committed once the SDK accepted, disposed (snapshot deleted) otherwise.</summary>
        public AttachmentReservation? Reservation { get; init; }
    }

    /// <summary>The fields of an extended report, in managed types.</summary>
    internal sealed class ExtendedReportData
    {
        public string? Summary { get; set; }

        public string? Description { get; set; }

        public byte[]? ScreenshotData { get; set; }

        public IReadOnlyDictionary<string, object> Attributes { get; set; } = new Dictionary<string, object>();

        public IReadOnlyList<string> Labels { get; set; } = Array.Empty<string>();

        /// <summary>The native severity value 1..5, or null when there is none.</summary>
        public int? Severity { get; set; }

        public IReadOnlyList<ReportAttachment> Attachments { get; set; } = Array.Empty<ReportAttachment>();
    }

    /// <summary>A report the SDK created: its opaque native handle and a snapshot of its fields.</summary>
    internal sealed record NativeExtendedReport(object Handle, ExtendedReportData Data);

    /// <summary>The native report as a report handler edits it, in managed types (the platform's proxy over the binding).</summary>
    internal interface INativeReportProxy : IReportLabelWriter
    {
        string Id { get; }

        BugseeIssueType Type { get; }

        /// <summary>The native severity 1..5, or 0 when unset.</summary>
        int NativeSeverity { get; set; }

        string? Summary { get; set; }

        string? Description { get; set; }

        string? UserIdentifier { get; set; }

        IReadOnlyList<string> Labels { get; }

        IReadOnlyDictionary<string, object> Attributes { get; }

        /// <summary>How many attachments the report holds already.</summary>
        int AttachmentCount { get; }

        bool AddAttachmentFile(string path, string name, string? mimeType, bool move);

        bool AddAttachmentBytes(byte[] data, string name, string? mimeType);

        void ClearAttachments();
    }

    /// <summary>What the native glue calls for the before/after report hooks.</summary>
    internal sealed record ReportHookContext(bool IsTerminating, ReportPath Path);

    /// <summary>The managed side of the hooks: the facade registers one of these with the seam.</summary>
    internal interface INativeReportHookSink
    {
        /// <summary>Before the report is created. <paramref name="complete"/> must be called (the sink guarantees it, exactly once).</summary>
        void OnBefore(INativeReportProxy report, ReportHookContext context, Action complete);

        /// <summary>After it was created (at least once per report). Same completion contract.</summary>
        void OnAfter(INativeReportProxy report, ReportHookContext context, Action complete);
    }

    /// <summary>
    /// The seam of the reports area (docs/facade/design-rules.md, "Seams"). Phase (a) ships it, the neutral implementation
    /// and a fake; the Android and iOS implementations are phase (b), see docs/facade/p5-exceptions-reports.md for the native members.
    /// </summary>
    internal interface INativeReports
    {
        /// <summary>True while the native SDK is launched.</summary>
        bool IsRunning { get; }

        /// <summary>Opens the report dialog. Android: <c>showReportDialog</c>; iOS: glue <c>showReportDialogWithSummary:...</c> (main hop inside the glue).</summary>
        bool ShowReportDialog(ReportRequest request);

        /// <summary>Uploads without UI. Android <c>upload</c> x3; iOS <c>uploadWithSummary:</c> x3.</summary>
        bool Upload(ReportRequest request);

        /// <summary>Creates a report; <paramref name="callback"/> runs once, null on failure. Android <c>createReport(listener)</c>; iOS <c>createReportWithCompletion:</c>.</summary>
        void CreateReport(Action<NativeExtendedReport?> callback);

        /// <summary>Uploads a report created by <see cref="CreateReport"/> with the managed edits applied. Android <c>upload(Report)</c>; iOS <c>uploadReport:</c>.</summary>
        bool UploadReport(object handle, ExtendedReportData data);

        /// <summary>Registers (or, with null, removes) the sink that gets the before/after report hooks.</summary>
        void SetHookSink(INativeReportHookSink? sink);
    }
}
