using System;

namespace BugseePlugin
{
    /// <summary>What the Bugsee SDK is doing, as the SDK reported it.</summary>
    public enum BugseeStatus
    {
        /// <summary>Bugsee has not been launched and the native SDK reported no status (or there is no native SDK). Android reports <see cref="Stopped"/> instead before the first launch.</summary>
        NotLaunched = 0,

        /// <summary>A launch is in progress.</summary>
        Launching = 1,

        /// <summary>Bugsee is running.</summary>
        Launched = 2,

        /// <summary>A stop is in progress.</summary>
        Stopping = 3,

        /// <summary>Bugsee was stopped.</summary>
        Stopped = 4,
    }

    /// <summary>Data of <c>Bugsee.StatusChanged</c>.</summary>
    public sealed class BugseeStatusChangedEventArgs : EventArgs
    {
        internal BugseeStatusChangedEventArgs(BugseeStatus status, BugseeStatus previousStatus)
        {
            Status = status;
            PreviousStatus = previousStatus;
        }

        /// <summary>The new status.</summary>
        public BugseeStatus Status { get; }

        /// <summary>The status before the change.</summary>
        public BugseeStatus PreviousStatus { get; }
    }
}
