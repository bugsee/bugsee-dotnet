using System;
using System.Collections.Generic;
using BugseePlugin.Bindings.iOS;
using NativeSdk = BugseePlugin.Bindings.iOS.BugseeNative;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Reports;
using BugseePlugin.Internal.Reports;
using BugseePlugin.Platforms.Ios;
using Foundation;

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class FacadeRuntime
    {
        // The iOS calls take a severity always; a request without one is the SDK's Medium (2).
        partial void CreateReportsNative(ref INativeReports? native) => native = new NativeReportsAdapter(new IosReportsNative(), IosReportsNative.MediumSeverity);
    }
}

namespace BugseePlugin.Platforms.Ios
{
    /// <summary>THIN: the iOS report calls behind <see cref="IReportsNativeApi"/>.</summary>
    internal sealed class IosReportsNative : IReportsNativeApi
    {
        /// <summary>The managed value of <c>BugseeSeverityLevelMedium</c>.</summary>
        public const int MediumSeverity = 2;

        public bool IsLaunched => IosLaunchState.IsLaunched;

        public void ShowDialog(string? summary, string? description, int? severity, IReadOnlyList<string>? labels) =>
            BGSNetBridge.ShowReportDialog(summary, description, Severity(severity), Labels(labels));

        public void Upload(string summary, string description, int? severity, IReadOnlyList<string>? labels) =>
            NativeSdk.Upload(summary, description, Severity(severity), Labels(labels));

        public void Create(Action<object?> created) =>
            NativeSdk.CreateReport(new BugseeExtendedReportHandler(report => created(report)));

        public ExtendedReportData Read(object handle)
        {
            var report = (BugseeExtendedReport)handle;
            return new ExtendedReportData
            {
                Summary = report.Summary,
                Description = report.ReportDescription,
                Severity = SeverityRules.FromNative(BugseePlugin.Internal.Safety.NativePlatform.Ios, (int)(ulong)report.Severity),
                Labels = report.Labels ?? Array.Empty<string>(),
                Attributes = Attributes(report.Attributes),
            };
        }

        public IExtendedReportWriter Writer(object handle) => new IosReportWriter((BugseeExtendedReport)handle);

        public void SetHookSink(INativeReportHookSink? sink) =>
            IosPlatformHost.EnsureStarted().ReportHandlers.SetHook(sink == null ? null : new IosReportHookBridge(sink));

        internal static Bindings.iOS.BugseeSeverityLevel Severity(int? value) =>
            (Bindings.iOS.BugseeSeverityLevel)(ulong)(value ?? MediumSeverity);

        private static string[]? Labels(IReadOnlyList<string>? labels)
        {
            if (labels == null)
            {
                return null;
            }
            var array = new string[labels.Count];
            for (var i = 0; i < array.Length; i++)
            {
                array[i] = labels[i];
            }
            return array;
        }

        private static IReadOnlyDictionary<string, object> Attributes(NSDictionary? native)
        {
            var result = new Dictionary<string, object>();
            if (native == null)
            {
                return result;
            }
            foreach (var pair in native)
            {
                if (pair.Key is not NSString key)
                {
                    continue;
                }
                switch (pair.Value)
                {
                    case NSString text:
                        result[key.ToString()] = text.ToString();
                        break;
                    case NSNumber number:
                        result[key.ToString()] = number.ObjCType == "c" ? number.BoolValue : number.ObjCType == "d" || number.ObjCType == "f" ? number.DoubleValue : (object)number.Int64Value;
                        break;
                }
            }
            return result;
        }
    }

    /// <summary>Writes the managed edits to a native extended report, then uploads it.</summary>
    internal sealed class IosReportWriter : IExtendedReportWriter
    {
        private readonly BugseeExtendedReport _report;

        public IosReportWriter(BugseeExtendedReport report)
        {
            _report = report;
        }

        public void SetSummary(string? summary) => _report.SetSummary(summary);

        public void SetDescription(string? description) => _report.SetDescription(description);

        public void SetSeverity(int severity) => _report.SetSeverity(IosReportsNative.Severity(severity));

        public void SetLabels(IReadOnlyList<string> labels)
        {
            var array = new string[labels.Count];
            for (var i = 0; i < array.Length; i++)
            {
                array[i] = labels[i];
            }
            _report.Labels = array;
        }

        public void ClearAttributes() => _report.ClearAllAttributes();

        public bool SetAttribute(string key, object value)
        {
            switch (ReportNativeRules.Classify(value))
            {
                case ReportValueKind.Text:
                    _report.SetAttribute(key, new NSString((string)value));
                    return true;
                case ReportValueKind.Boolean:
                    _report.SetAttribute(key, NSNumber.FromBoolean((bool)value));
                    return true;
                case ReportValueKind.Integer:
                    _report.SetAttribute(key, NSNumber.FromInt64(Convert.ToInt64(value)));
                    return true;
                case ReportValueKind.Number:
                    _report.SetAttribute(key, NSNumber.FromDouble(Convert.ToDouble(value)));
                    return true;
                default:
                    return false;
            }
        }

        public bool AddAttachment(ReportAttachment attachment)
        {
            var data = attachment.Path != null ? NSData.FromFile(attachment.Path) : attachment.Data != null ? NSData.FromArray(attachment.Data) : null;
            if (data == null)
            {
                return false;
            }
            var native = Bindings.iOS.BugseeAttachment.Create(attachment.Name, attachment.FileName ?? attachment.Name, data);
            if (native == null)
            {
                return false;
            }
            _report.SetAttachment(native);
            if (attachment.Move && attachment.Path != null)
            {
                // The extended report takes bytes, read above: the wrapper's snapshot is no longer needed.
                AttachmentLimiter.DeleteQuietly(attachment.Path);
            }
            return true;
        }

        // BugseeExtendedReport has no screenshot member (it needs a UIImage member from the binding; see p5-requests).
        public void SetScreenshot(byte[] image) => throw new NotSupportedException("The iOS extended report has no screenshot setter.");

        public void Upload() => NativeSdk.Upload(_report, null);
    }
}
