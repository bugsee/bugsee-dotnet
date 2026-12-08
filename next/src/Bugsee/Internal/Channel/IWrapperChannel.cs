using System;

namespace BugseePlugin.Internal.Channel
{
    internal enum ChannelPlatform
    {
        Android,
        Ios,
    }

    /// <summary>What the resolved native SDK can do. Probed once by the adapter when the channel arrives (5.2.8).</summary>
    [Flags]
    internal enum ChannelCapabilities
    {
        None = 0,

        /// <summary>
        /// The five-argument <c>log(..., timestamp)</c>. Android from v7.5.0; iOS from 7.0.0
        /// (<c>logWithTag:message:level:source:timestamp:</c>). The interface's <c>default</c> body does NOT help
        /// a caller on an older SDK, so this must be probed, never assumed.
        /// </summary>
        TimestampedLog = 1,

        /// <summary>
        /// <c>currentTimeMillis()</c> on the channel. Same releases as <see cref="TimestampedLog"/>; on iOS the
        /// probe is <c>respondsToSelector:@selector(currentTimeMillis)</c>.
        /// </summary>
        CurrentTimeMillis = 2,

        /// <summary><c>addBreadcrumb(crumb, requiresFiltering)</c>. Android v7.5.0, iOS 7.0.0.</summary>
        BreadcrumbRequiresFilteringFlag = 4,

        /// <summary><c>onWrapperReady()</c> (Android 7.5.0 wrapper startup hold). iOS has no such hook.</summary>
        WrapperReady = 8,

        /// <summary>Everything a 7.7.0 / 7.2.0 SDK has on the channel (WrapperReady is Android only).</summary>
        Modern = TimestampedLog | CurrentTimeMillis | BreadcrumbRequiresFilteringFlag,
    }

    /// <summary>
    /// Documented per-platform facts the managed core needs, so they live next to the code that uses them
    /// instead of in adapter heads.
    /// </summary>
    internal sealed class ChannelPlatformFacts
    {
        private ChannelPlatformFacts(ChannelPlatform platform, bool holdsNetworkUntilLaunched, bool nativeNetworkFactoryReturnsNull)
        {
            Platform = platform;
            HoldsNetworkUntilLaunched = holdsNetworkUntilLaunched;
            NativeNetworkFactoryReturnsNull = nativeNetworkFactoryReturnsNull;
        }

        public ChannelPlatform Platform { get; }

        /// <summary>
        /// iOS accepts <c>log</c> and breadcrumbs while Launching but DROPS <c>addNetworkEvent</c> until Launched
        /// (workbook 5.3.3; <c>Bugsee.m:2777-2788</c>); Android accepts all three while Launching.
        /// </summary>
        public bool HoldsNetworkUntilLaunched { get; }

        /// <summary>
        /// iOS 7.2.0 <c>createNetworkEvent</c> still returns nil unconditionally (iOS sync report 3.3). The adapter
        /// must build the event with the public <c>BugseeNetworkEvent</c> initializer instead and still submit with
        /// requiresFiltering = true. This flag only records the fact; the managed core never calls a factory.
        /// </summary>
        public bool NativeNetworkFactoryReturnsNull { get; }

        public static readonly ChannelPlatformFacts Android = new ChannelPlatformFacts(ChannelPlatform.Android, false, false);
        public static readonly ChannelPlatformFacts Ios = new ChannelPlatformFacts(ChannelPlatform.Ios, true, true);
    }

    /// <summary>
    /// The managed face of the native wrapper channel (Android <c>BugseeWrapperChannel</c>, iOS
    /// <c>BGSWrapperChannel</c>). Platform adapters implement it. All calls may arrive on any thread and the
    /// native side may run the customer's filter on the calling thread (5.4), so callers never hold a lock
    /// while calling, and implementations must NOT hop to another thread (2.5.2) or throw messages out of native.
    /// Privacy (1.6): an implementation never puts a native error message or a user value into an exception.
    /// </summary>
    internal interface IWrapperChannel
    {
        ChannelPlatformFacts Platform { get; }

        ChannelCapabilities Capabilities { get; }

        /// <summary>Four-argument log (no timestamp; stamped when the SDK receives it). Always available.</summary>
        void Log(string? tag, string? message, LogLevel? level, LogSource source);

        /// <summary>
        /// Five-argument log. Only called when <see cref="ChannelCapabilities.TimestampedLog"/> is set.
        /// <paramref name="timestampMillis"/> is on the SDK clock, or -1 (TIMESTAMP_NOW).
        /// </summary>
        void Log(string? tag, string? message, LogLevel? level, LogSource source, long timestampMillis);

        /// <summary>Always called with requiresFiltering = true (5.3.2): false skips the sanitizer on Android.</summary>
        void AddNetworkEvent(NetworkEventRecord networkEvent, bool requiresFiltering);

        /// <summary>
        /// When <see cref="ChannelCapabilities.BreadcrumbRequiresFilteringFlag"/> is missing the adapter calls the
        /// one-argument native form, which runs the SDK-side filter: that is the meaning of
        /// <c>true</c>, and <c>false</c> degrades to it (never to "skip every filter").
        /// </summary>
        void AddBreadcrumb(BreadcrumbRecord breadcrumb, bool requiresFiltering);

        /// <summary>The SDK clock. Only called when <see cref="ChannelCapabilities.CurrentTimeMillis"/> is set.</summary>
        long CurrentTimeMillis();

        /// <summary>Only called when <see cref="ChannelCapabilities.WrapperReady"/> is set. Idempotent natively.</summary>
        void OnWrapperReady();
    }

    internal static class ChannelConstants
    {
        /// <summary>
        /// <c>TIMESTAMP_NOW</c> (Android <c>BugseeWrapperChannel.TIMESTAMP_NOW = -1L</c>; iOS
        /// <c>BGSWrapperChannelTimestampNow = -1</c>): "stamp with the SDK's own now".
        /// </summary>
        public const long TimestampNow = -1;
    }
}
