using BugseePlugin.Internal.Channel;

namespace BugseePlugin.Internal.Facade.Capture
{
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
