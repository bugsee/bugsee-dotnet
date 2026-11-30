using System;
using System.Threading;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Adapters.Ios
{
    /// <summary>
    /// <see cref="IWrapperChannel"/> over the glue's channel accessor, with the iOS facts (workbook Part 5, iOS sync report):
    /// <list type="bullet">
    /// <item>The native channel is read through <see cref="IIosBridgeNative.GetChannel"/> on EVERY call and never cached
    /// (the glue's contract: a re-registration mints a new one).</item>
    /// <item>No call is hopped to another thread: the SDK runs the customer's filter on the calling thread (2.5.2).</item>
    /// <item>Network events always cross with <c>requiresFiltering = true</c>, whatever the caller passed (5.3.2): the
    /// iOS SDK's own default for the flag-less public call is NO, and a false skips the customer's filter.</item>
    /// <item>The native network-event factory returns nil in 7.1.0 and is never used; the event is built by the public
    /// initializer in the thin layer (<see cref="IosNetworkEventArgs"/>).</item>
    /// <item>iOS drops <c>addNetworkEvent</c> while Launching: <see cref="ChannelPlatformFacts.Ios"/> tells the holder to hold
    /// them until Launched.</item>
    /// <item>The tag is dropped natively (5.2.3); a null message is not forwarded (the SDK ignores non-strings anyway).</item>
    /// <item>A failure never carries native text (1.6): only fixed messages.</item>
    /// </list>
    /// </summary>
    internal sealed class IosWrapperChannel : IWrapperChannel
    {
        private readonly IIosBridgeNative _bridge;
        private long _rejectedNetworkEvents;
        private long _rejectedBreadcrumbs;

        public IosWrapperChannel(IIosBridgeNative bridge)
        {
            _bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
        }

        public ChannelPlatformFacts Platform => ChannelPlatformFacts.Ios;

        /// <summary>Probed on the channel that is current NOW (5.2.8). iOS has no wrapper-ready hook.</summary>
        public ChannelCapabilities Capabilities
        {
            get
            {
                var native = _bridge.GetChannel();
                if (native == null) return ChannelCapabilities.None;
                var caps = ChannelCapabilities.None;
                if (native.SupportsTimestampedLog) caps |= ChannelCapabilities.TimestampedLog;
                if (native.SupportsCurrentTimeMillis) caps |= ChannelCapabilities.CurrentTimeMillis;
                if (native.SupportsBreadcrumbFlag) caps |= ChannelCapabilities.BreadcrumbRequiresFilteringFlag;
                return caps;
            }
        }

        /// <summary>Network events not sent because their stage was unknown or their id empty.</summary>
        public long RejectedNetworkEventCount => Interlocked.Read(ref _rejectedNetworkEvents);

        /// <summary>Breadcrumbs not sent because their level was unknown after filtering.</summary>
        public long RejectedBreadcrumbCount => Interlocked.Read(ref _rejectedBreadcrumbs);

        public void Log(string? tag, string? message, LogLevel? level, LogSource source)
            => Log(tag, message, level, source, ChannelConstants.TimestampNow);

        public void Log(string? tag, string? message, LogLevel? level, LogSource source, long timestampMillis)
        {
            if (message == null) return;
            Native().Log(tag, message, level ?? LogLevel.Info, source, timestampMillis);
        }

        public void AddNetworkEvent(NetworkEventRecord networkEvent, bool requiresFiltering)
        {
            if (!IosEventMapping.TryMapNetwork(networkEvent, out var args))
            {
                Interlocked.Increment(ref _rejectedNetworkEvents);
                return;
            }
            // requiresFiltering is deliberately ignored: there is no way to skip the embedder's filter or the sanitizer.
            Native().AddNetworkEvent(args, true);
        }

        public void AddBreadcrumb(BreadcrumbRecord breadcrumb, bool requiresFiltering)
        {
            if (!IosEventMapping.TryMapBreadcrumb(breadcrumb, out var args))
            {
                Interlocked.Increment(ref _rejectedBreadcrumbs);
                return;
            }
            Native().AddBreadcrumb(args, requiresFiltering);
        }

        public long CurrentTimeMillis() => Native().CurrentTimeMillis();

        public void OnWrapperReady()
        {
            // iOS has no startup hold and no such hook (ChannelCapabilities.WrapperReady is Android only).
        }

        private IIosChannelNative Native()
            => _bridge.GetChannel() ?? throw new InvalidOperationException(SafeError.Describe("iOS wrapper channel lookup"));
    }
}
