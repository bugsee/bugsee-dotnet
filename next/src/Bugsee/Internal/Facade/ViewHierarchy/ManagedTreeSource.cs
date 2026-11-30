using System;
using BugseePlugin.Internal.Adapters.Droid;

namespace BugseePlugin.Internal.Facade.ViewHierarchy
{
    /// <summary>
    /// The managed answer to the SDK's <c>requestData("vh")</c> (design 4): gates, then the walk, one reply. It runs on the
    /// caller's (main) thread and replies before <see cref="Capture"/> returns, so the SDK's own timer never starts. It never
    /// hops, waits or blocks, and nothing it does can throw into the SDK.
    /// </summary>
    internal sealed class ManagedTreeSource : IViewHierarchySource
    {
        public ManagedTreeSource(
            Func<IBugseeViewHierarchyProvider?> provider,
            IViewHierarchyHost host,
            IGeometryProbe probe,
            ISecureRegions secure,
            IWalkClock? clock = null,
            ViewTreeLimits? limits = null)
        {
        }

        public void Capture(Action<string?> reply)
        {
        }
    }
}
