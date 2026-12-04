using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Lifecycle;

namespace BugseePlugin.Internal.Facade.Lifecycle
{
    /// <summary>
    /// Native lifecycle event to the public event args (facade plan E1). By explicit table, never by parsing the name into the
    /// enum, so the obsolete old values (Started, Resumed, Paused) can never be produced. An unknown name keeps its name and
    /// gets the type Unknown.
    /// </summary>
    internal static class LifecycleEventMapper
    {
        private static readonly Dictionary<string, BugseeLifecycleEventType> Types = new Dictionary<string, BugseeLifecycleEventType>(StringComparer.Ordinal)
        {
            [LifecycleEventNames.Launching] = BugseeLifecycleEventType.Launching,
            [LifecycleEventNames.Launched] = BugseeLifecycleEventType.Launched,
            [LifecycleEventNames.Stopping] = BugseeLifecycleEventType.Stopping,
            [LifecycleEventNames.Stopped] = BugseeLifecycleEventType.Stopped,
            [LifecycleEventNames.BlackoutStarted] = BugseeLifecycleEventType.BlackoutStarted,
            [LifecycleEventNames.BlackoutEnded] = BugseeLifecycleEventType.BlackoutEnded,
            [LifecycleEventNames.RelaunchedAfterCrash] = BugseeLifecycleEventType.RelaunchedAfterCrash,
            [LifecycleEventNames.BeforeReportShown] = BugseeLifecycleEventType.BeforeReportShown,
            [LifecycleEventNames.AfterReportShown] = BugseeLifecycleEventType.AfterReportShown,
            [LifecycleEventNames.BeforeReportUploaded] = BugseeLifecycleEventType.BeforeReportUploaded,
            [LifecycleEventNames.AfterReportUploaded] = BugseeLifecycleEventType.AfterReportUploaded,
            [LifecycleEventNames.BeforeReportAssembled] = BugseeLifecycleEventType.BeforeReportAssembled,
            [LifecycleEventNames.AfterReportAssembled] = BugseeLifecycleEventType.AfterReportAssembled,
            [LifecycleEventNames.ReportAssemblyFailed] = BugseeLifecycleEventType.ReportAssemblyFailed,
            [LifecycleEventNames.ReportUploadFailed] = BugseeLifecycleEventType.ReportUploadFailed,
            [LifecycleEventNames.ReportUploadFailedWithFutureRetry] = BugseeLifecycleEventType.ReportUploadFailedWithFutureRetry,
            // Not among the 16 names of the pinned SDKs; mapped in case a later SDK sends them (the old enum had them).
            ["BeforeFeedbackShown"] = BugseeLifecycleEventType.BeforeFeedbackShown,
            ["AfterFeedbackShown"] = BugseeLifecycleEventType.AfterFeedbackShown,
        };

        public static BugseeLifecycleEventArgs ToArgs(LifecycleEvent native)
        {
            var type = Types.TryGetValue(native.Name, out var known) ? known : BugseeLifecycleEventType.Unknown;
            return new BugseeLifecycleEventArgs(native.Name, type, native.ReportId);
        }
    }
}
