using System;

namespace BugseePlugin.Internal.Facade.Lifecycle
{
    /// <summary>The deadlines of the lifecycle area. A native callback that does not answer in time loses to the deadline.</summary>
    internal static class LifecycleTimings
    {
        /// <summary>Launch completion.</summary>
        public static readonly TimeSpan Launch = TimeSpan.FromSeconds(30);

        /// <summary>Stop completion.</summary>
        public static readonly TimeSpan Stop = TimeSpan.FromSeconds(10);

        /// <summary>Data deletion (the cap of facade plan 12.7).</summary>
        public static readonly TimeSpan Delete = TimeSpan.FromMilliseconds(1500);
    }
}
