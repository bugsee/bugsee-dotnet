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

        public BindingReportNative(BGSReportContract report)
        {
            _report = report ?? throw new ArgumentNullException(nameof(report));
        }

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

        public IReadOnlyList<string> Labels
        {
            get
            {
                var result = new List<string>();
                var labels = _report.Labels;
                if (labels == null) return result;
                for (nuint i = 0; i < labels.Count; i++) result.Add(labels.GetItem<NSString>(i).ToString());
                return result;
            }
        }

        public IReadOnlyDictionary<string, object> Attributes
        {
            get
            {
                var result = new Dictionary<string, object>();
                var attributes = _report.Attributes;
                if (attributes == null) return result;
                foreach (var pair in attributes)
                {
                    object? value = pair.Value switch
                    {
                        NSString s => s.ToString(),
                        NSNumber n when n.ObjCType == "c" || n.ObjCType == "B" => n.BoolValue,
                        NSNumber n when n.ObjCType == "d" || n.ObjCType == "f" => n.DoubleValue,
                        NSNumber n => n.Int64Value,
                        _ => null,
                    };
                    if (value != null) result[pair.Key.ToString()] = value;
                }
                return result;
            }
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
