namespace BugseePlugin.Internal.Lifecycle
{
    /// <summary>
    /// One lifecycle event after the managed layer has looked at it. Deliberately has no
    /// member that says a report exists: a lifecycle event is NEVER proof of a report
    /// (workbook 4.7; <c>RelaunchedAfterCrash</c> fires without one). <see cref="ReportId"/>
    /// is only the id the event advertises.
    /// </summary>
    internal sealed class LifecycleEvent
    {
        public LifecycleEvent(string name, bool isKnown, SdkStatus? statusChange, string? advertisedReportId, object? data)
        {
            Name = name;
            IsKnown = isKnown;
            StatusChange = statusChange;
            ReportId = advertisedReportId;
            Data = data;
        }

        /// <summary>The name with the native prefix removed once (or the name unchanged if it had none).</summary>
        public string Name { get; }

        /// <summary>True when the name is one this wrapper knows. Unknown names are still forwarded (4.3).</summary>
        public bool IsKnown { get; }

        /// <summary>Non-null only for Launching, Launched, Stopping, Stopped (4.6).</summary>
        public SdkStatus? StatusChange { get; }

        /// <summary>The id carried by a report-id event (4.5), if the data was a non-empty string. Not proof of anything.</summary>
        public string? ReportId { get; }

        /// <summary>The raw native payload, untouched.</summary>
        public object? Data { get; }
    }
}
