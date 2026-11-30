using System;
using BugseePlugin.Internal.Channel;

namespace BugseePlugin.Internal.Facade.Capture
{
    /// <summary>
    /// The native log filter as the SDK calls it: the line, whether the line is PROTECTED (a line the app wrote through
    /// the SDK's own log call, which an echo drop must never remove, workbook 5.5.3) and the decision callback.
    /// <paramref name="decide"/> with null drops the line. The adapter calls it exactly as the SDK asks and never blocks.
    /// </summary>
    internal delegate void NativeLogFilter(LogEvent line, bool isProtected, Action<LogEvent?> decide);

    /// <summary>
    /// SEAM of the capture area (docs/facade/design-rules.md, "Seams"; phase (b) members are listed in docs/facade/capture.md).
    /// What the capture logic needs from the native side, in managed types. Calls are direct and synchronous (design rule 6),
    /// never posted; the filter setters take effect before they return (workbook 5.6.1).
    /// </summary>
    internal interface INativeCapture
    {
        /// <summary>
        /// The process-wide holder of the wrapper channel (the one the platform host feeds from <c>setWrapper</c> and from
        /// lifecycle events), or null when there is no native SDK (plain net8.0).
        /// </summary>
        ChannelHolder? Channel { get; }

        /// <summary>The capture limit for one network body, in bytes (the launch option <c>MaxNetworkBodySize</c>).</summary>
        int MaxNetworkBodyBytes { get; }

        /// <summary>Installs the filter the SDK runs for every log line it records, or removes it (null). Android <c>setLogEventFilter</c>, iOS <c>+setLogEventFilter:</c>.</summary>
        void SetLogFilter(NativeLogFilter? filter);

        /// <summary>Installs or removes the network event filter. iOS: the installed block must still call <c>defaultNetworkSanitizer</c> (iOS sync report 2.4).</summary>
        void SetNetworkEventFilter(ManagedFilter<NetworkEventRecord>? filter);

        /// <summary>Installs or removes the breadcrumb filter. Android <c>setBreadcrumbFilter</c>, iOS <c>+setBreadcrumbFilter:</c>.</summary>
        void SetBreadcrumbFilter(ManagedFilter<BreadcrumbRecord>? filter);
    }

    /// <summary>Plain net8.0: there is no native SDK, so nothing is captured and nothing is installed.</summary>
    internal sealed class NeutralCapture : INativeCapture
    {
        /// <summary>The default capture limit for a network body, 100 KiB.</summary>
        public const int DefaultMaxNetworkBodyBytes = 100 * 1024;

        public static NeutralCapture Instance { get; } = new NeutralCapture();

        public ChannelHolder? Channel => null;

        public int MaxNetworkBodyBytes => DefaultMaxNetworkBodyBytes;

        public void SetLogFilter(NativeLogFilter? filter)
        {
        }

        public void SetNetworkEventFilter(ManagedFilter<NetworkEventRecord>? filter)
        {
        }

        public void SetBreadcrumbFilter(ManagedFilter<BreadcrumbRecord>? filter)
        {
        }
    }
}
