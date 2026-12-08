using System;
using System.Collections.Generic;
using Android.Graphics;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Reports;
using BugseePlugin.Internal.Reports;
using BugseePlugin.Platforms.Droid;
using Com.Bugsee.Library.Contracts.Options;
using Com.Bugsee.Library.Contracts.Reporting;
using NativeBugsee = Com.Bugsee.Library.Bugsee;

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class FacadeRuntime
    {
        partial void CreateReportsNative(ref INativeReports? native) => native = new NativeReportsAdapter(new AndroidReportsNative());
    }
}

namespace BugseePlugin.Platforms.Droid
{
    /// <summary>THIN: the Android report calls behind <see cref="IReportsNativeApi"/>. Overload choice and value kinds come from <see cref="ReportNativeRules"/>.</summary>
    internal sealed class AndroidReportsNative : IReportsNativeApi
    {
        public bool IsLaunched => NativeBugsee.Launched;

        public void ShowDialog(string? summary, string? description, int? severity, IReadOnlyList<string>? labels)
        {
            switch (ReportNativeRules.ShapeFor(summary != null || description != null, severity, labels))
            {
                case ReportCallShape.None:
                    NativeBugsee.ShowReportDialog();
                    break;
                case ReportCallShape.Text:
                    NativeBugsee.ShowReportDialog(summary, description);
                    break;
                case ReportCallShape.TextSeverity:
                    NativeBugsee.ShowReportDialog(summary, description, Severity(severity));
                    break;
                default:
                    NativeBugsee.ShowReportDialog(summary, description, Severity(severity), new List<string>(labels!));
                    break;
            }
        }

        public void Upload(string summary, string description, int? severity, IReadOnlyList<string>? labels)
        {
            switch (ReportNativeRules.ShapeFor(true, severity, labels))
            {
                case ReportCallShape.Text:
                    NativeBugsee.Upload(summary, description);
                    break;
                case ReportCallShape.TextSeverity:
                    NativeBugsee.Upload(summary, description, Severity(severity));
                    break;
                default:
                    NativeBugsee.Upload(summary, description, Severity(severity), new List<string>(labels!));
                    break;
            }
        }

        public void Create(Action<object?> created) => NativeBugsee.CreateReport(new CreationListener(created));

        public ExtendedReportData Read(object handle) => AndroidReportReader.Read((IReport)handle);

        public IExtendedReportWriter Writer(object handle) => new AndroidReportWriter((IReport)handle);

        public void SetHookSink(INativeReportHookSink? sink) =>
            AndroidPlatformHost.Instance.SetReportHandler(
                sink == null ? null : new AndroidReportHookBridge(sink, report => report is IReport native ? new AndroidReportProxy(native) : null));

        // A severity the app did not give (labels without one) is the SDK's Medium.
        internal static IssueSeverity Severity(int? value) =>
            (value.HasValue ? IssueSeverity.FromIntValue(value.Value) : null) ?? IssueSeverity.Medium!;

        private sealed class CreationListener : Java.Lang.Object, IReportCreationListener
        {
            private readonly Action<object?> _created;

            public CreationListener(Action<object?> created)
            {
                _created = created;
            }

            public void OnCreated(IReport? report) => _created(report);
        }
    }

    /// <summary>Reads the native report into the managed shape (conversions only).</summary>
    internal static class AndroidReportReader
    {
        public static ExtendedReportData Read(IReport report) => new ExtendedReportData
        {
            Summary = report.Summary,
            Description = report.Description,
            Severity = report.Severity == null ? null : SeverityRules.FromNative(BugseePlugin.Internal.Safety.NativePlatform.Android, report.Severity.Value),
            Labels = report.Labels == null ? Array.Empty<string>() : new List<string>(report.Labels),
            Attributes = Attributes(report),
        };

        public static IReadOnlyDictionary<string, object> Attributes(IReport report)
        {
            var result = new Dictionary<string, object>();
            var map = report.Attributes;
            if (map == null)
            {
                return result;
            }
            foreach (var pair in map)
            {
                switch (pair.Value)
                {
                    case Java.Lang.String text:
                        result[pair.Key] = text.ToString();
                        break;
                    case Java.Lang.Boolean flag:
                        result[pair.Key] = flag.BooleanValue();
                        break;
                    case Java.Lang.Long whole:
                        result[pair.Key] = whole.LongValue();
                        break;
                    case Java.Lang.Integer whole:
                        result[pair.Key] = (long)whole.IntValue();
                        break;
                    case Java.Lang.Double number:
                        result[pair.Key] = number.DoubleValue();
                        break;
                }
            }
            return result;
        }
    }

    /// <summary>Writes the managed edits to a native report, then uploads it.</summary>
    internal sealed class AndroidReportWriter : IExtendedReportWriter
    {
        private readonly IReport _report;

        public AndroidReportWriter(IReport report)
        {
            _report = report;
        }

        public void SetSummary(string? summary) => _report.Summary = summary;

        public void SetDescription(string? description) => _report.Description = description;

        public void SetSeverity(int severity) => _report.Severity = AndroidReportsNative.Severity(severity);

        public void SetLabels(IReadOnlyList<string> labels) => _report.Labels = new List<string>(labels);

        public void ClearAttributes() => _report.ClearAllAttributes();

        public bool SetAttribute(string key, object value)
        {
            switch (ReportNativeRules.Classify(value))
            {
                case ReportValueKind.Text:
                    _report.SetAttribute(key, new Java.Lang.String((string)value));
                    return true;
                case ReportValueKind.Boolean:
                    _report.SetAttribute(key, Java.Lang.Boolean.ValueOf((bool)value));
                    return true;
                case ReportValueKind.Integer:
                    _report.SetAttribute(key, Java.Lang.Long.ValueOf(Convert.ToInt64(value)));
                    return true;
                case ReportValueKind.Number:
                    _report.SetAttribute(key, Java.Lang.Double.ValueOf(Convert.ToDouble(value)));
                    return true;
                default:
                    return false;
            }
        }

        public bool AddAttachment(ReportAttachment attachment)
        {
            IAttachment? added = null;
            if (attachment.Path != null)
            {
                // A snapshot (Move) is the wrapper's own copy: the SDK takes it over.
                added = _report.AddAttachment(new Java.IO.File(attachment.Path), attachment.Name, null, attachment.Move);
            }
            else if (attachment.Data != null)
            {
                added = _report.AddAttachment(attachment.Data, attachment.Name, null);
            }
            if (added != null && attachment.FileName != null)
            {
                added.SetFileName(attachment.FileName);
            }
            return added != null;
        }

        public void SetScreenshot(byte[] image)
        {
            using var bitmap = BitmapFactory.DecodeByteArray(image, 0, image.Length) ?? throw new InvalidOperationException("The screenshot bytes are not an image.");
            _report.SetScreenshot(bitmap);
        }

        public void Upload() => NativeBugsee.Upload(_report);
    }

    /// <summary>The native report as a report handler edits it (conversions only).</summary>
    internal sealed class AndroidReportProxy : INativeReportProxy
    {
        private readonly IReport _report;

        public AndroidReportProxy(IReport report)
        {
            _report = report;
        }

        public string Id => _report.Id ?? string.Empty;

        public BugseeIssueType Type =>
            Equals(_report.Type, IssueType.Crash) ? BugseeIssueType.Crash :
            Equals(_report.Type, IssueType.Error) ? BugseeIssueType.Error : BugseeIssueType.Bug;

        public int NativeSeverity
        {
            get => _report.Severity?.Value ?? 0;
            set => _report.Severity = AndroidReportsNative.Severity(value);
        }

        public string? Summary { get => _report.Summary; set => _report.Summary = value; }

        public string? Description { get => _report.Description; set => _report.Description = value; }

        public string? UserIdentifier { get => _report.Email; set => _report.Email = value; }

        public IReadOnlyList<string> Labels => _report.Labels == null ? Array.Empty<string>() : new List<string>(_report.Labels);

        public IReadOnlyDictionary<string, object> Attributes => AndroidReportReader.Attributes(_report);

        public int AttachmentCount => _report.Attachments?.Count ?? 0;

        public void ReplaceLabels(IReadOnlyList<string> labels) => _report.Labels = new List<string>(labels);

        public bool AddAttachmentFile(string path, string name, string? mimeType, bool move) =>
            _report.AddAttachment(new Java.IO.File(path), name, mimeType, move) != null;

        public bool AddAttachmentBytes(byte[] data, string name, string? mimeType) =>
            _report.AddAttachment(data, name, mimeType) != null;

        public void ClearAttachments() => _report.ClearAttachments();
    }
}
