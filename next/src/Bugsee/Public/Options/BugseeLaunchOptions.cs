using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Core;

namespace BugseePlugin
{
    /// <summary>
    /// Base class of the launch options. Do not create it directly: use <see cref="AndroidLaunchOptions"/> on Android and
    /// <see cref="IOSLaunchOptions"/> on iOS. Only what you set is sent to the SDK; everything else keeps the native
    /// default, which can differ per platform. The object is not thread-safe: configure it, then launch.
    /// </summary>
    public class BugseeLaunchOptions : IBugseeLaunchOptions
    {
        internal const string FrameRateName = "FrameRate";
        internal const string MaxRecordingTimeName = "MaxRecordingTime";
        internal const string ShakeToReportName = "ShakeToReport";
        internal const string CrashReportName = "CrashReport";
        internal const string VideoEnabledName = "VideoEnabled";
        internal const string CaptureLogsName = "CaptureLogs";
        internal const string MonitorNetworkName = "MonitorNetwork";
        internal const string ReportPrioritySelectorName = "ReportPrioritySelector";
        internal const string DefaultCrashPriorityName = "DefaultCrashPriority";
        internal const string DefaultBugPriorityName = "DefaultBugPriority";
        internal const string ScreenshotEnabledName = "ScreenshotEnabled";
        internal const string ViewHierarchyEnabledName = "ViewHierarchyEnabled";
        internal const string WifiOnlyUploadName = "WifiOnlyUpload";
        internal const string MaxDataSizeName = "MaxDataSize";
        internal const string MaxNetworkBodySizeName = "MaxNetworkBodySize";
        internal const string CaptureDeviceAndNetworkNamesName = "CaptureDeviceAndNetworkNames";
        internal const string ReportSummaryRequiredName = "ReportSummaryRequired";
        internal const string ReportDescriptionRequiredName = "ReportDescriptionRequired";
        internal const string ReportEmailRequiredName = "ReportEmailRequired";
        internal const string DetectExitName = "DetectExit";
        internal const string CaptureBreadcrumbsName = "CaptureBreadcrumbs";
        internal const string MaxPendingReportsName = "MaxPendingReports";
        internal const string MaxPendingReportAgeName = "MaxPendingReportAge";
        internal const string DetectHangName = "DetectHang";
        internal const string PerformanceEnabledName = "PerformanceEnabled";
        internal const string PerformanceSampleRateName = "PerformanceSampleRate";

        internal BugseeLaunchOptions()
        {
        }

        /// <summary>Returns the options you set, by property name, plus custom options by key. Stub.</summary>
        public IDictionary<string, object> SerializeOptions() => new Dictionary<string, object>();

        /// <summary>Forgets every value you set. Stub.</summary>
        public virtual void Reset()
        {
        }

        /// <summary>Sets a custom option. Stub.</summary>
        public void SetCustomOption(string optionKey, object optionValue)
        {
        }

        /// <summary>The wrapper default crash signal mask applies when unset. Stub.</summary>
        public string? Endpoint { get; set; }

        /// <summary>Crash signals to catch. Stub.</summary>
        public BugseeCrashSignals? CrashSignals { get; set; }

        /// <summary>Reserved. Stub.</summary>
        public BugseeCrashHandlerStrategy CrashHandlerStrategy { get; set; }

        /// <summary>Alias of <see cref="DetectExit"/>. Stub.</summary>
        public bool DetectAppExit { get; set; }

        internal IReadOnlyDictionary<string, object?> ExplicitValues => new Dictionary<string, object?>();

        internal IReadOnlyList<KeyValuePair<string, object?>> CustomOptions => new List<KeyValuePair<string, object?>>();

        /// <summary>Video frame rate. Reads as <c>BugseeFrameRate.High</c> until set; an unset value is not sent and the native default applies.</summary>
        public BugseeFrameRate FrameRate { get; set; }

        /// <summary>Maximum recording duration in seconds. Reads as <c>60</c> until set; an unset value is not sent and the native default applies.</summary>
        public int MaxRecordingTime { get; set; }

        /// <summary>Lets the user trigger a report by shaking the device. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool ShakeToReport { get; set; }

        /// <summary>Catches and reports application crashes. The native SDKs allow only one crash detector at a time; turn this off if you use another solution for crashes. Reads as <c>true</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool CrashReport { get; set; }

        /// <summary>Enables video recording. Reads as <c>true</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool VideoEnabled { get; set; }

        /// <summary>Captures console logs. Reads as <c>true</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool CaptureLogs { get; set; }

        /// <summary>Captures network traffic. Reads as <c>true</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool MonitorNetwork { get; set; }

        /// <summary>Lets the user change the priority when reporting manually. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool ReportPrioritySelector { get; set; }

        /// <summary>Default priority of crash reports. Reads as <c>BugseeSeverityLevel.Blocker</c> until set; an unset value is not sent and the native default applies.</summary>
        public BugseeSeverityLevel DefaultCrashPriority { get; set; }

        /// <summary>Default priority of bug reports. Reads as <c>BugseeSeverityLevel.High</c> until set; an unset value is not sent and the native default applies.</summary>
        public BugseeSeverityLevel DefaultBugPriority { get; set; }

        /// <summary>Attaches a screenshot to reports. Reads as <c>true</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool ScreenshotEnabled { get; set; }

        /// <summary>Captures the view hierarchy. Reads as <c>true</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool ViewHierarchyEnabled { get; set; }

        /// <summary>Uploads reports only on a Wi-Fi connection. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool WifiOnlyUpload { get; set; }

        /// <summary>Upper bound of the disk space Bugsee uses, in megabytes. Oldest recordings, even unsent ones, are removed beyond it. The native default differs per platform. Reads as <c>50</c> until set; an unset value is not sent and the native default applies.</summary>
        public int MaxDataSize { get; set; }

        /// <summary>Maximum size of a captured network request or response body, in bytes. Reads as <c>20480</c> until set; an unset value is not sent and the native default applies.</summary>
        public int MaxNetworkBodySize { get; set; }

        /// <summary>Captures device and network names (otherwise "redacted" is used). iOS only; skipped on Android. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool CaptureDeviceAndNetworkNames { get; set; }

        /// <summary>Makes the summary field mandatory in the reporting UI. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool ReportSummaryRequired { get; set; }

        /// <summary>Makes the description field mandatory in the reporting UI. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool ReportDescriptionRequired { get; set; }

        /// <summary>Makes the email field mandatory in the reporting UI. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool ReportEmailRequired { get; set; }

        /// <summary>Detects any process termination (the user unloads the app, the system terminates it) and reports it as an error. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool DetectExit { get; set; }

        /// <summary>Captures the breadcrumb trail. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool CaptureBreadcrumbs { get; set; }

        /// <summary>Maximum number of reports kept while waiting for upload. Reads as <c>30</c> until set; an unset value is not sent and the native default applies.</summary>
        public int MaxPendingReports { get; set; }

        /// <summary>Maximum age of a pending report, in days. Reads as <c>30</c> until set; an unset value is not sent and the native default applies.</summary>
        public int MaxPendingReportAge { get; set; }

        /// <summary>Detects and reports application hangs. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool DetectHang { get; set; }

        /// <summary>Enables performance monitoring. Reads as <c>true</c> until set; an unset value is not sent and the native default applies.</summary>
        public bool PerformanceEnabled { get; set; }

        /// <summary>Probability, 0 to 1, that a performance transaction is sampled. Reads as <c>0.01f</c> until set; an unset value is not sent and the native default applies.</summary>
        public float PerformanceSampleRate { get; set; }
    }
}
