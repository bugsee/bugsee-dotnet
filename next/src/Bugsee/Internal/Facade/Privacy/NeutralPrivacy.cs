using System;
using System.Threading;
using BugseePlugin.Internal.Privacy;

namespace BugseePlugin.Internal.Facade.Privacy
{
    /// <summary>
    /// Plain net8.0 (no native SDK), design rule 9: the blackout flag and the manual rectangles live in memory (the registry
    /// here serves nobody) so app code and tests read back what they set; the native-view calls are dropped.
    /// One instance per <c>FacadeRuntime</c>.
    /// </summary>
    internal sealed class NeutralPrivacy : INativePrivacy
    {
        private int _blackout;

        public NeutralPrivacy()
        {
            Registry = new SecureRegionRegistry(NativeUnit.Points, new UnboundedDisplay());
        }

        public SecureRegionRegistry Registry { get; }

        public void PublishSecureRectangles()
        {
        }

        public void StartBlackout() => Volatile.Write(ref _blackout, 1);

        public void EndBlackout() => Volatile.Write(ref _blackout, 0);

        public bool IsBlackout => Volatile.Read(ref _blackout) == 1;

        public bool AddSecureView(object view) => false;

        public bool RemoveSecureView(object view) => false;

        public bool AddSecureWebView(object webView) => false;

        public bool AddSecureActivity(Type activityType) => false;

        private sealed class UnboundedDisplay : IDisplayMetrics
        {
            public DisplayGeometry GetGeometry(int displayId) => new DisplayGeometry(1_000_000, 1_000_000, 1.0);
        }
    }
}
