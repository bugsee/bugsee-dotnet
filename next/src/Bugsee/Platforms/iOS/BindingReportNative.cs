using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Adapters.Ios;
using BugseePlugin.Bindings.iOS;
using Foundation;

namespace BugseePlugin.Platforms.Ios
{
    /// <summary><see cref="IIosReportNative"/> over the SDK's <c>BGSReportContract</c>. Conversions only.</summary>
    internal sealed class BindingReportNative : IIosReportNative
    {
        private readonly BGSReportContract _report;
        private readonly bool _completionAwaited;

        public BindingReportNative(BGSReportContract report)
        {
            _report = report ?? throw new ArgumentNullException(nameof(report));
            // Read here, on the SDK's callback thread, synchronously: the answer describes the calling thread only.
            _completionAwaited = BGSNetBridge.ReportHandlerCompletionAwaited;
        }

        public bool CompletionAwaited => _completionAwaited;
        public string ReportId => _report.ReportId;
        public string ReportType => _report.Type;

        public string? Summary { get => _report.Summary; set => _report.Summary = value; }
        public string? Description { get => _report.ReportDescription; set => _report.ReportDescription = value; }
        public string? Email { get => _report.Email; set => _report.Email = value; }

        public int Severity
        {
            get => (int)(ulong)_report.Severity;
            set => _report.Severity = (Bindings.iOS.BugseeSeverityLevel)(ulong)value;
        }

        public int AttachmentCount => (int)_report.Attachments.Count;

        public void ReplaceLabels(IReadOnlyList<string> labels)
        {
            var array = new string[labels.Count];
            for (var i = 0; i < array.Length; i++) array[i] = labels[i];
            _report.ReplaceLabels(array);
        }

        public void ClearLabels() => _report.ClearLabels();

        public bool AddAttachmentFromFile(string path, string name, string? mimeType, bool move)
            => _report.AddAttachment(path, name, mimeType, move) != null;

        public bool AddAttachmentFromBytes(byte[] data, string name, string? mimeType)
            => _report.AddAttachment(NSData.FromArray(data), name, mimeType) != null;

        public void ClearAttachments() => _report.ClearAttachments();
    }
}
