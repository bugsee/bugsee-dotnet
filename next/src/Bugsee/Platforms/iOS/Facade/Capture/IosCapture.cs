using System;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Capture;
using BugseePlugin.Internal.Options;
using BugseePlugin.Platforms.Ios;
using Foundation;
using NativeBugsee = BugseePlugin.Bindings.iOS.BugseeNative;
using NativeLogEvent = BugseePlugin.Bindings.iOS.BugseeLogEvent;
using NativeNetworkEvent = BugseePlugin.Bindings.iOS.BugseeNetworkEvent;

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class FacadeRuntime
    {
        partial void CreateCaptureNative(ref INativeCapture? native) => native = new BugseePlugin.Platforms.Ios.IosCapture();
    }
}

namespace BugseePlugin.Platforms.Ios
{
    /// <summary>
    /// THIN iOS implementation of the capture seam. Every decision is in <c>Internal/Facade/Capture</c>; this installs the native
    /// filter blocks, wraps the native entries and says what keep and drop mean on iOS: keep calls the decision block with the entry,
    /// drop calls it with nil. The network block runs the SDK's default sanitizer first, because installing a network filter turns the
    /// built-in redaction off (iOS sync report 2.4). Nothing is posted and nothing waits. NOT run on a simulator or device.
    /// </summary>
    internal sealed class IosCapture : INativeCapture
    {
        public ChannelHolder? Channel => IosPlatformHost.EnsureStarted().Channel;

        public int MaxNetworkBodyBytes => NativeCaptureNames.BodyLimitFrom(ReadBodyLimit);

        public void SetLogFilter(NativeLogFilter? filter)
        {
            if (filter == null)
            {
                NativeBugsee.SetLogEventFilter(null);
                return;
            }
            NativeBugsee.SetLogEventFilter((native, decision) =>
                NativeLogGlue.Run(new IosLogEntry(native), filter, () => decision(native), () => decision(null)));
        }

        public void SetNetworkEventFilter(ManagedFilter<NetworkEventRecord>? filter)
        {
            if (filter == null)
            {
                NativeBugsee.SetNetworkEventFilter(null);
                return;
            }
            NativeBugsee.SetNetworkEventFilter((native, decision) =>
                NativeNetworkGlue.Run(
                    new IosNetworkEntry(native),
                    filter,
                    () => NativeBugsee.DefaultNetworkSanitizer.Sanitize(native),
                    () => decision(native),
                    () => decision(null)));
        }

        public void SetBreadcrumbFilter(ManagedFilter<BreadcrumbRecord>? filter)
        {
            if (filter == null)
            {
                NativeBugsee.SetBreadcrumbFilter(null);
                return;
            }
            NativeBugsee.SetBreadcrumbFilter((native, decision) =>
                NativeBreadcrumbGlue.Run(new IosBreadcrumbEntry(native), filter, () => decision(native), () => decision(null)));
        }

        private static object? ReadBodyLimit()
        {
            var options = NativeBugsee.GetLaunchOptions();
            if (options == null || !options.TryGetValue(new NSString(OptionKeys.CaptureNetworkBodySizeLimit.Key), out var value)) return null;
            return (value as NSNumber)?.Int64Value;
        }
    }
}
