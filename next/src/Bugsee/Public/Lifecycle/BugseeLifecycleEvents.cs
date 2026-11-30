using System;

namespace BugseePlugin
{
    /// <summary>
    /// The kind of a lifecycle event. Names and numbers of the first values are those of the previous SDK. A native event
    /// this version does not know has the type <see cref="Unknown"/>; its <see cref="BugseeLifecycleEventArgs.Name"/> is
    /// still delivered.
    /// </summary>
    public enum BugseeLifecycleEventType
    {
        /// <summary>The event is not one this version knows. Look at the name.</summary>
        Unknown = -1,

        /// <summary>Bugsee was launched.</summary>
        Launched = 0,

        /// <summary>Never raised by SDK 7.x (the previous SDK's "started after stop"); launch raises <see cref="Launching"/> and <see cref="Launched"/>.</summary>
        [Obsolete("The 7.x SDKs never raise this event; use Launching and Launched.", false)]
        Started = 1,

        /// <summary>Bugsee was stopped.</summary>
        Stopped = 2,

        /// <summary>Never raised by SDK 7.x.</summary>
        [Obsolete("The 7.x SDKs never raise this event.", false)]
        Resumed = 3,

        /// <summary>Never raised by SDK 7.x.</summary>
        [Obsolete("The 7.x SDKs never raise this event.", false)]
        Paused = 4,

        /// <summary>Bugsee launched and found a pending crash report: the app was probably relaunched after a crash. It does not prove a report exists.</summary>
        RelaunchedAfterCrash = 5,

        /// <summary>Right before the reporting UI is shown.</summary>
        BeforeReportShown = 6,

        /// <summary>The reporting UI was shown.</summary>
        AfterReportShown = 7,

        /// <summary>A report is about to be uploaded.</summary>
        BeforeReportUploaded = 8,

        /// <summary>A report was uploaded.</summary>
        AfterReportUploaded = 9,

        /// <summary>Right before the feedback UI is shown.</summary>
        BeforeFeedbackShown = 10,

        /// <summary>The feedback UI was shown.</summary>
        AfterFeedbackShown = 11,

        /// <summary>A report is about to be assembled.</summary>
        BeforeReportAssembled = 12,

        /// <summary>A report was assembled.</summary>
        AfterReportAssembled = 13,

        /// <summary>A launch started.</summary>
        Launching = 14,

        /// <summary>A stop started.</summary>
        Stopping = 15,

        /// <summary>Blackout started.</summary>
        BlackoutStarted = 16,

        /// <summary>Blackout ended.</summary>
        BlackoutEnded = 17,

        /// <summary>Assembling a report failed.</summary>
        ReportAssemblyFailed = 18,

        /// <summary>Uploading a report failed for good.</summary>
        ReportUploadFailed = 19,

        /// <summary>Uploading a report failed; it will be retried later.</summary>
        ReportUploadFailedWithFutureRetry = 20,
    }

    /// <summary>Data of <c>Bugsee.LifecycleEvent</c>.</summary>
    public sealed class BugseeLifecycleEventArgs : EventArgs
    {
        internal BugseeLifecycleEventArgs(string name, BugseeLifecycleEventType type, string? reportId)
        {
            Name = name;
            Type = type;
            ReportId = reportId;
        }

        /// <summary>The event name as the SDK reported it, without the SDK's prefix. Always set, also for <see cref="BugseeLifecycleEventType.Unknown"/>.</summary>
        public string Name { get; }

        /// <summary>The kind of event.</summary>
        public BugseeLifecycleEventType Type { get; }

        /// <summary>The report id the event advertises, for the report events that carry one. An advertised id is not proof that a report exists.</summary>
        public string? ReportId { get; }
    }

    /// <summary>A handler of lifecycle events (the previous SDK's form, see <c>Bugsee.SetLifecycleEventHandler</c>).</summary>
    /// <param name="eventType">The kind of event.</param>
    public delegate void BugseeLifecycleEventHandler(BugseeLifecycleEventType eventType);

    /// <summary>Supplies an Android context for the obsolete context-provider launch.</summary>
    /// <returns>The context object (ignored; the application context is used).</returns>
    public delegate object BugseeLaunchContextProviderHandler();
}
