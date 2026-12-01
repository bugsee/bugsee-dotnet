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

        private readonly object _gate = new object();
        private readonly Dictionary<string, object?> _values = new Dictionary<string, object?>(StringComparer.Ordinal);
        private readonly List<KeyValuePair<string, object?>> _custom = new List<KeyValuePair<string, object?>>();

        internal BugseeLaunchOptions()
        {
        }

        /// <summary>
        /// Returns what you set: property values by property name and custom options by key. Unset properties are not
        /// included, which is also what the SDK is told at launch.
        /// </summary>
        /// <remarks>Without a native SDK: same result. Never throws.</remarks>
        public IDictionary<string, object> SerializeOptions()
        {
            var result = new Dictionary<string, object>(StringComparer.Ordinal);
            lock (_gate)
            {
                foreach (var pair in _values)
                {
                    if (pair.Value != null)
                    {
                        result[pair.Key] = pair.Value;
                    }
                }
                foreach (var pair in _custom)
                {
                    if (pair.Value != null)
                    {
                        result[pair.Key] = pair.Value;
                    }
                }
            }
            return result;
        }

        /// <summary>Forgets every value you set (custom options included); every property reads as its default again.</summary>
        /// <remarks>Without a native SDK: same. Never throws.</remarks>
        public virtual void Reset()
        {
            lock (_gate)
            {
                _values.Clear();
                _custom.Clear();
            }
        }

        /// <summary>
        /// Sets an option by its raw native key (<c>com.bugsee.option.*</c>). A key the SDK on this platform does not
        /// accept is skipped at launch with a warning in an attached debugger. A null key or value is ignored.
        /// </summary>
        /// <param name="optionKey">The native option key.</param>
        /// <param name="optionValue">The value: a string, bool, number, or an enum's integer value.</param>
        /// <remarks>Without a native SDK: stored, never sent. Never throws.</remarks>
        public void SetCustomOption(string optionKey, object optionValue)
        {
            if (string.IsNullOrEmpty(optionKey))
            {
                Guard.InvalidArgument(nameof(optionKey));
                return;
            }
            if (optionValue == null)
            {
                Guard.InvalidArgument(nameof(optionValue));
                return;
            }
            lock (_gate)
            {
                _custom.RemoveAll(p => string.Equals(p.Key, optionKey, StringComparison.Ordinal));
                _custom.Add(new KeyValuePair<string, object?>(optionKey, optionValue));
            }
        }

        /// <summary>
        /// Endpoint of a Bugsee on-premises or test server, WITHOUT the API version (for example
        /// <c>https://bugsee.example.com</c>). Null (the default) uses the Bugsee cloud. An invalid endpoint makes the
        /// launch return <see cref="LaunchResult.Refused"/> rather than silently use the cloud.
        /// </summary>
        /// <remarks>Without a native SDK: stored, never sent. Never throws.</remarks>
        public string? Endpoint
        {
            get => Get<string?>(EndpointName, null);
            set => Put(EndpointName, value);
        }

        /// <summary>
        /// The native crash signals to catch. Null (the default) lets the wrapper choose: SIGABRT, SIGILL and SIGTRAP,
        /// plus SIGFPE on arm64. SIGSEGV and SIGBUS are left out because the .NET runtimes turn them into managed
        /// exceptions (see docs/facade/p2-lifecycle.md); pass <see cref="BugseeCrashSignals.All"/> to catch them too and
        /// accept that a caught <see cref="NullReferenceException"/> may then be reported as a native crash.
        /// </summary>
        /// <remarks>Without a native SDK: stored, never sent. Never throws.</remarks>
        public BugseeCrashSignals? CrashSignals
        {
            get => Get<BugseeCrashSignals?>(CrashSignalsName, null);
            set => Put(CrashSignalsName, value);
        }

        /// <summary>
        /// RESERVED and currently INERT: setting it changes nothing. It is the place for the strategy of the native crash
        /// handler (how it is ordered against the .NET runtime's own signal handlers). The native crash gate that would
        /// honour it does not exist yet, so do not rely on any value.
        /// </summary>
        /// <remarks>Without a native SDK: stored, never sent. Never throws.</remarks>
        public BugseeCrashHandlerStrategy CrashHandlerStrategy
        {
            get => Get(CrashHandlerStrategyName, BugseeCrashHandlerStrategy.Default);
            set => Put(CrashHandlerStrategyName, value);
        }

        /// <summary>Alias of <see cref="DetectExit"/> (the name the previous SDK used).</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool DetectAppExit
        {
            get => DetectExit;
            set => DetectExit = value;
        }

        internal const string EndpointName = "Endpoint";
        internal const string CrashSignalsName = "CrashSignals";
        internal const string CrashHandlerStrategyName = "CrashHandlerStrategy";

        internal IReadOnlyDictionary<string, object?> ExplicitValues
        {
            get
            {
                lock (_gate)
                {
                    return new Dictionary<string, object?>(_values, StringComparer.Ordinal);
                }
            }
        }

        internal IReadOnlyList<KeyValuePair<string, object?>> CustomOptions
        {
            get
            {
                lock (_gate)
                {
                    return _custom.ToArray();
                }
            }
        }

        internal T Get<T>(string name, T fallback)
        {
            lock (_gate)
            {
                return _values.TryGetValue(name, out var value) && value is T typed ? typed : fallback;
            }
        }

        internal void Put(string name, object? value)
        {
            lock (_gate)
            {
                if (value == null)
                {
                    _values.Remove(name);
                }
                else
                {
                    _values[name] = value;
                }
            }
        }

        internal static void Reject(string property)
        {
            FacadeDiagnostics.Warn(property + ": the value is out of range and was ignored.");
        }

        /// <summary>Video frame rate. Reads as <c>BugseeFrameRate.High</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public BugseeFrameRate FrameRate
        {
            get => Get(FrameRateName, BugseeFrameRate.High);
            set
            {
                Put(FrameRateName, value);
            }
        }

        /// <summary>Maximum recording duration in seconds. Reads as <c>60</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public int MaxRecordingTime
        {
            get => Get(MaxRecordingTimeName, 60);
            set
            {
            if (value < 0)
            {
                Reject(nameof(MaxRecordingTime));
                return;
            }
                Put(MaxRecordingTimeName, value);
            }
        }

        /// <summary>Lets the user trigger a report by shaking the device. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool ShakeToReport
        {
            get => Get(ShakeToReportName, false);
            set
            {
                Put(ShakeToReportName, value);
            }
        }

        /// <summary>Catches and reports application crashes. The native SDKs allow only one crash detector at a time; turn this off if you use another solution for crashes. Reads as <c>true</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool CrashReport
        {
            get => Get(CrashReportName, true);
            set
            {
                Put(CrashReportName, value);
            }
        }

        /// <summary>Enables video recording. Reads as <c>true</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool VideoEnabled
        {
            get => Get(VideoEnabledName, true);
            set
            {
                Put(VideoEnabledName, value);
            }
        }

        /// <summary>Captures console logs. Reads as <c>true</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool CaptureLogs
        {
            get => Get(CaptureLogsName, true);
            set
            {
                Put(CaptureLogsName, value);
            }
        }

        /// <summary>Captures network traffic. Reads as <c>true</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool MonitorNetwork
        {
            get => Get(MonitorNetworkName, true);
            set
            {
                Put(MonitorNetworkName, value);
            }
        }

        /// <summary>Lets the user change the priority when reporting manually. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool ReportPrioritySelector
        {
            get => Get(ReportPrioritySelectorName, false);
            set
            {
                Put(ReportPrioritySelectorName, value);
            }
        }

        /// <summary>Default priority of crash reports. Reads as <c>BugseeSeverityLevel.Blocker</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public BugseeSeverityLevel DefaultCrashPriority
        {
            get => Get(DefaultCrashPriorityName, BugseeSeverityLevel.Blocker);
            set
            {
                Put(DefaultCrashPriorityName, value);
            }
        }

        /// <summary>Default priority of bug reports. Reads as <c>BugseeSeverityLevel.High</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public BugseeSeverityLevel DefaultBugPriority
        {
            get => Get(DefaultBugPriorityName, BugseeSeverityLevel.High);
            set
            {
                Put(DefaultBugPriorityName, value);
            }
        }

        /// <summary>Attaches a screenshot to reports. Reads as <c>true</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool ScreenshotEnabled
        {
            get => Get(ScreenshotEnabledName, true);
            set
            {
                Put(ScreenshotEnabledName, value);
            }
        }

        /// <summary>Captures the view hierarchy. Reads as <c>true</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool ViewHierarchyEnabled
        {
            get => Get(ViewHierarchyEnabledName, true);
            set
            {
                Put(ViewHierarchyEnabledName, value);
            }
        }

        /// <summary>Uploads reports only on a Wi-Fi connection. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool WifiOnlyUpload
        {
            get => Get(WifiOnlyUploadName, false);
            set
            {
                Put(WifiOnlyUploadName, value);
            }
        }

        /// <summary>Upper bound of the disk space Bugsee uses, in megabytes. Oldest recordings, even unsent ones, are removed beyond it. The native default differs per platform. Reads as <c>50</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public int MaxDataSize
        {
            get => Get(MaxDataSizeName, 50);
            set
            {
            if (value < 0)
            {
                Reject(nameof(MaxDataSize));
                return;
            }
                Put(MaxDataSizeName, value);
            }
        }

        /// <summary>Maximum size of a captured network request or response body, in bytes. Reads as <c>20480</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public int MaxNetworkBodySize
        {
            get => Get(MaxNetworkBodySizeName, 20480);
            set
            {
            if (value < 0)
            {
                Reject(nameof(MaxNetworkBodySize));
                return;
            }
                Put(MaxNetworkBodySizeName, value);
            }
        }

        /// <summary>Captures device and network names (otherwise "redacted" is used). iOS only; skipped on Android. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool CaptureDeviceAndNetworkNames
        {
            get => Get(CaptureDeviceAndNetworkNamesName, false);
            set
            {
                Put(CaptureDeviceAndNetworkNamesName, value);
            }
        }

        /// <summary>Makes the summary field mandatory in the reporting UI. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool ReportSummaryRequired
        {
            get => Get(ReportSummaryRequiredName, false);
            set
            {
                Put(ReportSummaryRequiredName, value);
            }
        }

        /// <summary>Makes the description field mandatory in the reporting UI. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool ReportDescriptionRequired
        {
            get => Get(ReportDescriptionRequiredName, false);
            set
            {
                Put(ReportDescriptionRequiredName, value);
            }
        }

        /// <summary>Makes the email field mandatory in the reporting UI. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool ReportEmailRequired
        {
            get => Get(ReportEmailRequiredName, false);
            set
            {
                Put(ReportEmailRequiredName, value);
            }
        }

        /// <summary>Detects any process termination (the user unloads the app, the system terminates it) and reports it as an error. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool DetectExit
        {
            get => Get(DetectExitName, false);
            set
            {
                Put(DetectExitName, value);
            }
        }

        /// <summary>Captures the breadcrumb trail. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool CaptureBreadcrumbs
        {
            get => Get(CaptureBreadcrumbsName, false);
            set
            {
                Put(CaptureBreadcrumbsName, value);
            }
        }

        /// <summary>Maximum number of reports kept while waiting for upload. Reads as <c>30</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public int MaxPendingReports
        {
            get => Get(MaxPendingReportsName, 30);
            set
            {
            if (value < 0)
            {
                Reject(nameof(MaxPendingReports));
                return;
            }
                Put(MaxPendingReportsName, value);
            }
        }

        /// <summary>Maximum age of a pending report, in days. Reads as <c>30</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public int MaxPendingReportAge
        {
            get => Get(MaxPendingReportAgeName, 30);
            set
            {
            if (value < 0)
            {
                Reject(nameof(MaxPendingReportAge));
                return;
            }
                Put(MaxPendingReportAgeName, value);
            }
        }

        /// <summary>Detects and reports application hangs. Reads as <c>false</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool DetectHang
        {
            get => Get(DetectHangName, false);
            set
            {
                Put(DetectHangName, value);
            }
        }

        /// <summary>Enables performance monitoring. Reads as <c>true</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public bool PerformanceEnabled
        {
            get => Get(PerformanceEnabledName, true);
            set
            {
                Put(PerformanceEnabledName, value);
            }
        }

        /// <summary>Probability, 0 to 1, that a performance transaction is sampled. Reads as <c>0.01f</c> until set; an unset value is not sent and the native default applies.</summary>
        /// <remarks>Without a native SDK: stored and readable, never sent. Never throws.</remarks>
        public float PerformanceSampleRate
        {
            get => Get(PerformanceSampleRateName, 0.01f);
            set
            {
            if (!(value >= 0f && value <= 1f))
            {
                Reject(nameof(PerformanceSampleRate));
                return;
            }
                Put(PerformanceSampleRateName, value);
            }
        }
    }
}
