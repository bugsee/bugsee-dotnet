using System;
using System.Threading;

namespace BugseePlugin.Internal.Channel
{
    /// <summary>Whether the SDK-side breadcrumb filters run on a submitted breadcrumb.</summary>
    internal enum BreadcrumbSdkFiltering
    {
        /// <summary>DEFAULT. <c>requiresFiltering = true</c>: the customer's native filter still runs (Flutter style).</summary>
        Run = 0,

        /// <summary>
        /// <c>requiresFiltering = false</c>. TRAP (5.3.6): this skips EVERY app breadcrumb filter, not only the
        /// wrapper's, it skips default URL redaction of http breadcrumbs, and on iOS it also skips the timestamp
        /// clamp. Only choose it when the wrapper has already redacted everything and no native filter exists.
        /// On an SDK without the flag the call degrades to the one-argument form, i.e. to <see cref="Run"/>.
        /// </summary>
        Skip = 1,
    }

    /// <summary>
    /// Hands managed breadcrumbs to the channel (workbook 5.3.5, 5.3.6).
    /// - The level is a managed NAME; it is mapped per platform by <see cref="BreadcrumbLevelTable"/> in the
    ///   adapter, and an unknown name is rejected before anything crosses (<see cref="BreadcrumbResult.RejectedLevel"/>).
    ///   A null level is allowed (Android's level is nullable) and crosses as null.
    /// - The timestamp follows <see cref="ResolveTimestamp"/> per platform.
    /// </summary>
    internal sealed class BreadcrumbSubmitter
    {
        private readonly ChannelHolder _holder;
        private readonly FilterPipeline<BreadcrumbRecord> _pipeline;
        private readonly BreadcrumbSdkFiltering _filtering;
        private readonly IClock _clock;
        private ManagedFilter<BreadcrumbRecord>? _filter;

        public BreadcrumbSubmitter(
            ChannelHolder holder,
            FilterPipeline<BreadcrumbRecord> pipeline,
            BreadcrumbSdkFiltering filtering = BreadcrumbSdkFiltering.Run,
            IClock? clock = null)
        {
            _clock = clock ?? SystemTimeSource.Instance;
            _holder = holder ?? throw new ArgumentNullException(nameof(holder));
            _pipeline = pipeline ?? throw new ArgumentNullException(nameof(pipeline));
            _filtering = filtering;
        }

        public void SetFilter(ManagedFilter<BreadcrumbRecord>? filter) => Volatile.Write(ref _filter, filter);

        public enum BreadcrumbResult
        {
            Accepted,
            RejectedLevel,
        }

        /// <summary>
        /// Per-platform timestamp rule (5.3.6). <paramref name="supplied"/> is on the SDK clock. 0 means "let the SDK stamp".
        /// iOS: the number is epoch milliseconds even though the type says seconds, and the SDK does not clamp it
        /// on the no-filter path, so a zero, negative or later-than-now time is replaced with the SDK clock;
        /// anything else passes as is. Android: a valid in-range time passes as is; a zero, negative or
        /// later-than-now time becomes 0 so the SDK stamps it. Without a readable SDK clock neither platform can
        /// verify a value, so both send 0; no made-up time (5.2.8).
        /// </summary>
        public static long ResolveTimestamp(ChannelPlatform platform, long supplied, IWrapperChannel? channel)
        {
            if (!SdkClock.TryRead(channel, out var now)) return 0;
            var valid = supplied > 0 && supplied <= now;
            if (valid) return supplied;
            return platform == ChannelPlatform.Ios ? now : 0;
        }

        public BreadcrumbResult Add(BreadcrumbRecord crumb)
        {
            if (crumb == null) throw new ArgumentNullException(nameof(crumb));
            if (crumb.Level != null && !IsManagedLevel(crumb.Level)) return BreadcrumbResult.RejectedLevel;

            var channel = _holder.Current;
            // Stamp when produced, on the SDK clock. Without a readable SDK clock (no channel yet) keep a managed
            // monotonic reading and convert it when sent; 0 ("SDK stamps") only if no clock can be read then either.
            var produced = crumb;
            if (crumb.TimestampMillis <= 0)
            {
                var sdk = SdkClock.StampAtProduction(channel, _clock, out var producedAt);
                produced = sdk >= 0 ? crumb.With(sdk) : crumb.With(0).WithProducedAt(producedAt);
            }

            var filter = Volatile.Read(ref _filter);
            if (filter == null)
            {
                Deliver(produced);
            }
            else
            {
                _pipeline.Run(produced, filter, r => Deliver(r.TimestampMillis <= 0 && r.ProducedAtMs < 0 ? r.WithProducedAt(produced.ProducedAtMs) : r), FilterDeadlinePolicy.For(FilterKind.Breadcrumb, channel?.Platform.Platform));
            }
            return BreadcrumbResult.Accepted;
        }

        private static bool IsManagedLevel(string level)
        {
            foreach (var name in BreadcrumbLevelTable.ManagedNames)
            {
                if (string.Equals(name, level, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private long _rejectedAfterFilter;

        /// <summary>Filter results dropped because the filter rewrote the level to an unknown name.</summary>
        public long RejectedAfterFilterCount => Interlocked.Read(ref _rejectedAfterFilter);

        private void Deliver(BreadcrumbRecord crumb)
        {
            if (crumb.Level != null && !IsManagedLevel(crumb.Level))
            {
                Interlocked.Increment(ref _rejectedAfterFilter);
                return;
            }
            DeliverChecked(crumb);
        }

        private void DeliverChecked(BreadcrumbRecord crumb)
            => _holder.Submit(SubmissionKind.Breadcrumb, channel =>
            {
                var supplied = crumb.TimestampMillis;
                if (supplied <= 0 && crumb.ProducedAtMs >= 0)
                {
                    var converted = SdkClock.ConvertAtSend(crumb.ProducedAtMs, channel, _clock);
                    if (converted > 0) supplied = converted;
                }
                var stamped = crumb.With(ResolveTimestamp(channel.Platform.Platform, supplied, channel));
                var requiresFiltering = _filtering == BreadcrumbSdkFiltering.Run
                    || (channel.Capabilities & ChannelCapabilities.BreadcrumbRequiresFilteringFlag) == 0;
                channel.AddBreadcrumb(stamped, requiresFiltering);
            });
    }
}
