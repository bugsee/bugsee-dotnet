using System.Threading;
using BugseePlugin.Internal.Lifecycle;

namespace BugseePlugin.Internal.Facade.Performance
{
    /// <summary>
    /// The <see cref="INativePerformance.Session"/> counter of the platform seams: neither SDK has a session id, so the facade
    /// moves to a new session whenever the SDK reports <c>Stopped</c> (a relaunch follows with fresh native state) and
    /// handles of an earlier session are inert. Fed by the lifecycle dispatcher; thread-safe.
    /// </summary>
    internal sealed class SpanSessionTracker
    {
        private long _session;

        public long Current => Interlocked.Read(ref _session);

        public void OnLifecycle(LifecycleEvent evt)
        {
            if (evt != null && evt.StatusChange == SdkStatus.Stopped)
            {
                Interlocked.Increment(ref _session);
            }
        }
    }
}
