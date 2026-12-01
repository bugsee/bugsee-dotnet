using System;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Capture;
using BugseePlugin.Internal.Options;
using BugseePlugin.Platforms.Droid;
using NativeBugsee = Com.Bugsee.Library.Bugsee;

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class FacadeRuntime
    {
        partial void CreateCaptureNative(ref INativeCapture? native) => native = new BugseePlugin.Platforms.Droid.AndroidCapture();
    }
}

namespace BugseePlugin.Platforms.Droid
{
    /// <summary>
    /// THIN Android implementation of the capture seam. Every decision (classification, write-back, fail-closed, exactly-once)
    /// is in <c>Internal/Facade/Capture</c>; this installs the native filters, wraps the native entries and says what keep and
    /// drop mean on Android: keep calls the SDK callback with the entry, drop does not call it (the SDK forgets the event when
    /// the callback never runs). Nothing is posted, nothing waits, nothing is caught here that the glue does not already contain.
    /// NOT run on a device (docs/facade/capture.md).
    /// </summary>
    internal sealed class AndroidCapture : INativeCapture
    {
        // The SDK holds a filter strongly, so each is kept for the life of the process and never captures a view or activity.
        private AndroidEventFilter? _log;
        private AndroidEventFilter? _network;
        private AndroidEventFilter? _breadcrumb;

        public ChannelHolder? Channel => AndroidPlatformHost.Instance.ChannelHolder;

        /// <summary>Measured: the Android SDK does not call its log filter for Bugsee.Log lines.</summary>
        public bool NativeFiltersExplicitLog => true;

        /// <summary>Measured: AndroidMessageHandler goes through URLConnection, which the SDK records too.</summary>
        public bool NativeCapturesHttpClientTraffic => false;

        /// <summary>Measured: the platform's trace listener writes a Trace line to logcat and the SDK captures that copy.</summary>
        public bool NativeEchoesTraceToProcessLog => false;

        public int MaxNetworkBodyBytes => NativeCaptureNames.BodyLimitFrom(ReadBodyLimit);

        public void SetLogFilter(NativeLogFilter? filter)
        {
            _log = filter == null ? null : new AndroidEventFilter((entry, callback) =>
                NativeLogGlue.Run(new AndroidLogEntry(entry), filter, () => callback.Run(entry), () => { }));
            NativeBugsee.SetLogEventFilter(_log);
        }

        public void SetNetworkEventFilter(ManagedFilter<NetworkEventRecord>? filter)
        {
            // Measured: a native network filter replaces the SDK's built-in redaction, so the default sanitizer runs first (as on iOS).
            _network = filter == null ? null : new AndroidEventFilter((entry, callback) =>
            {
                var wrapped = new AndroidNetworkEntry(entry);
                NativeNetworkGlue.Run(wrapped, filter, wrapped.SanitizeWithDefault, () => callback.Run(entry), () => { });
            });
            NativeBugsee.SetNetworkEventFilter(_network);
        }

        public void SetBreadcrumbFilter(ManagedFilter<BreadcrumbRecord>? filter)
        {
            _breadcrumb = filter == null ? null : new AndroidEventFilter((entry, callback) =>
                NativeBreadcrumbGlue.Run(new AndroidBreadcrumbEntry(entry), filter, () => callback.Run(entry), () => { }));
            NativeBugsee.SetBreadcrumbFilter(_breadcrumb);
        }

        private static object? ReadBodyLimit()
        {
            var map = NativeBugsee.LaunchOptions?.ToMap();
            if (map == null || !map.TryGetValue(OptionKeys.CaptureNetworkBodySizeLimit.Key, out var value)) return null;
            return (value as Java.Lang.Number)?.LongValue();
        }
    }
}
