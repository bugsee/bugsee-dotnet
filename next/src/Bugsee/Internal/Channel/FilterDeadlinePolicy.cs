using System;

namespace BugseePlugin.Internal.Channel
{
    internal enum FilterKind
    {
        Log,
        Network,
        Breadcrumb,
    }

    /// <summary>
    /// How long the wrapper waits for a filter decision (workbook 5.5.6 and 5.5.7, AS UPDATED by the iOS sync
    /// report). Both SDKs now give a filter 10 s (<see cref="SdkDeadline"/>): Android recycles the pooled log
    /// and network entry at 10 s (<c>FILTER_CALLBACK_TIMEOUT_MS</c>), iOS 7.2.0 resolves a filter event with
    /// nil at 10 s (<c>BGSFilterDeadlineDefaultSeconds</c>) for log, network AND breadcrumb and ignores a late
    /// reply. The wrapper forgets the request STRICTLY EARLIER (<see cref="DefaultDeadline"/>) and never
    /// completes it with a made-up value: forgetting discards the answer, it does not pass the item through.
    ///
    /// Exception: Android breadcrumbs. That pool is not recycled on a timeout, an unanswered filter is not
    /// recorded and a late reply still writes the same entry, so a timer there would either leak the crumb
    /// or drop one the SDK would record. No deadline (null) for that cell.
    /// </summary>
    internal static class FilterDeadlinePolicy
    {
        public static readonly TimeSpan SdkDeadline = TimeSpan.FromSeconds(10);

        public static readonly TimeSpan DefaultDeadline = TimeSpan.FromSeconds(9);

        /// <summary>
        /// The deadline for a request, or null for "no timer". <paramref name="platform"/> null (no channel yet,
        /// i.e. a purely managed pre-submit filter) uses the default for every kind.
        /// </summary>
        public static TimeSpan? For(FilterKind kind, ChannelPlatform? platform)
        {
            if (platform == ChannelPlatform.Android && kind == FilterKind.Breadcrumb) return null;
            return DefaultDeadline;
        }
    }
}
