using BugseePlugin.Internal.Lifecycle;

namespace BugseePlugin.Internal.Facade.Lifecycle
{
    /// <summary>Native lifecycle event to the public event args. Stub.</summary>
    internal static class LifecycleEventMapper
    {
        public static BugseeLifecycleEventArgs ToArgs(LifecycleEvent native) =>
            new BugseeLifecycleEventArgs(string.Empty, BugseeLifecycleEventType.Unknown, null);
    }
}
