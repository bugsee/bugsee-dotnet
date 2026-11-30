using BugseePlugin.Internal.Lifecycle;

namespace BugseePlugin.Internal.Facade.Performance
{
    internal sealed class SpanSessionTracker
    {
        public long Current => 0;

        public void OnLifecycle(LifecycleEvent evt)
        {
        }
    }
}
