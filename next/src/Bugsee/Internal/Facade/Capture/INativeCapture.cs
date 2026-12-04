using System;
using BugseePlugin.Internal.Channel;

namespace BugseePlugin.Internal.Facade.Capture
{
    /// <summary>
    /// The native log filter as the SDK calls it: the line, whether the line is PROTECTED (a line the app wrote through
    /// the SDK's own log call, which an echo drop must never remove, workbook 5.5.3) and the decision callback.
    /// <paramref name="fromWrapper"/> is true when the line is one the wrapper itself submitted through the channel (the SDK
    /// runs its filter on those too); such a line is never an echo of the process output and is exempt from the echo drop.
    /// <paramref name="decide"/> with null drops the line. The adapter calls it exactly as the SDK asks and never blocks.
    /// </summary>
    internal delegate void NativeLogFilter(LogEvent line, bool isProtected, bool fromWrapper, Action<LogEvent?> decide);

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

        /// <summary>
        /// True when the SDK runs its log filter on a line the app wrote with <c>Bugsee.Log</c>. Android: false (measured on a device,
        /// V finding logs.filter-redacts-api), so the wrapper runs the app's filter on those lines itself. iOS: not measured, so it
        /// keeps the default (true) and the wrapper does not run the filter a second time.
        /// </summary>
        bool NativeFiltersExplicitLog => true;

        /// <summary>
        /// True when the SDK also records, natively, the traffic an <c>HttpClient</c> call sends (Android: <c>AndroidMessageHandler</c> goes
        /// through <c>URLConnection</c>, measured on a device, V finding network.dead-port-once). The wrapper then drops the SDK's second copy
        /// of an exchange it records itself. iOS: not measured, default false.
        /// </summary>
        bool NativeCapturesHttpClientTraffic => false;

        /// <summary>
        /// True when the platform's own trace listener copies a <c>Trace.WriteLine</c> line to the process log and the SDK captures that
        /// copy as a second line (Android logcat, measured, V finding logs.trace-once). The wrapper then drops that copy once. Default false:
        /// iOS is not measured, and arming the echo drop would install a native log filter that runs managed code on every native log line.
        /// </summary>
        bool NativeEchoesTraceToProcessLog => false;

        /// <summary>Installs the filter the SDK runs for every log line it records, or removes it (null). Android <c>setLogEventFilter</c>, iOS <c>+setLogEventFilter:</c>.</summary>
        void SetLogFilter(NativeLogFilter? filter);

        /// <summary>Installs or removes the network event filter. iOS: the installed block must still call <c>defaultNetworkSanitizer</c> (iOS sync report 2.4).</summary>
        void SetNetworkEventFilter(ManagedFilter<NetworkEventRecord>? filter);

        /// <summary>Installs or removes the breadcrumb filter. Android <c>setBreadcrumbFilter</c>, iOS <c>+setBreadcrumbFilter:</c>.</summary>
        void SetBreadcrumbFilter(ManagedFilter<BreadcrumbRecord>? filter);
    }
}
