using System.Collections.Generic;

namespace BugseePlugin.Internal.Lifecycle
{
    /// <summary>
    /// The native lifecycle event names. Both SDKs dispatch by name with the prefix
    /// <see cref="Prefix"/> (workbook 4.1). The 16 names below are the Android
    /// <c>LifecycleEvents.java</c> (v7.6.1) set. The iOS sync report counts only 15 <c>BGSLifecycleEvent*</c>
    /// constants in <c>BugseeSPI.h</c> (7.1.0); which one is missing is unverified. A test pins this list against a copy of that extraction;
    /// an optional test compares it with the live SDK sources when pointed at them.
    /// </summary>
    internal static class LifecycleEventNames
    {
        public const string Prefix = "com.bugsee.lifecycle.";

        public const string Launching = "Launching";
        public const string Launched = "Launched";
        public const string Stopping = "Stopping";
        public const string Stopped = "Stopped";
        public const string BlackoutEnded = "BlackoutEnded";
        public const string BlackoutStarted = "BlackoutStarted";
        public const string RelaunchedAfterCrash = "RelaunchedAfterCrash";
        public const string BeforeReportShown = "BeforeReportShown";
        public const string AfterReportShown = "AfterReportShown";
        public const string BeforeReportUploaded = "BeforeReportUploaded";
        public const string AfterReportUploaded = "AfterReportUploaded";
        public const string BeforeReportAssembled = "BeforeReportAssembled";
        public const string AfterReportAssembled = "AfterReportAssembled";
        public const string ReportAssemblyFailed = "ReportAssemblyFailed";
        public const string ReportUploadFailedWithFutureRetry = "ReportUploadFailedWithFutureRetry";
        public const string ReportUploadFailed = "ReportUploadFailed";

        /// <summary>Every name this wrapper knows (prefix stripped).</summary>
        public static readonly IReadOnlyList<string> All = new[]
        {
            Launching, Launched, Stopping, Stopped, BlackoutEnded, BlackoutStarted,
            RelaunchedAfterCrash, BeforeReportShown, AfterReportShown, BeforeReportUploaded,
            AfterReportUploaded, BeforeReportAssembled, AfterReportAssembled,
            ReportAssemblyFailed, ReportUploadFailedWithFutureRetry, ReportUploadFailed,
        };

        /// <summary>
        /// Events whose <c>data</c> is the report id (workbook 4.5). <c>Before/AfterReportShown</c>
        /// are deliberately NOT here: iOS 7.1.0 passes nil, Android may pass a request id.
        /// </summary>
        public static readonly IReadOnlyList<string> ReportIdCarrying = new[]
        {
            BeforeReportAssembled, AfterReportAssembled, ReportAssemblyFailed,
            BeforeReportUploaded, AfterReportUploaded, ReportUploadFailed,
            ReportUploadFailedWithFutureRetry,
        };
    }
}
