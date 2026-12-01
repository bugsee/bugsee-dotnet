namespace BugseePlugin
{
    /// <summary>
    /// The terminal status of a span or transaction. The names and order are the native SDKs' (iOS <c>BGSSpanStatus</c>
    /// 0 to 5, Android <c>SpanStatus</c> by name); a test pins them against the pinned SDK files.
    /// </summary>
    public enum BugseeSpanStatus
    {
        /// <summary>The operation succeeded.</summary>
        Ok = 0,

        /// <summary>The operation failed.</summary>
        Error = 1,

        /// <summary>The operation timed out.</summary>
        Timeout = 2,

        /// <summary>The operation was cancelled.</summary>
        Cancelled = 3,

        /// <summary>The operation did not finish before its deadline.</summary>
        DeadlineExceeded = 4,

        /// <summary>The outcome is not known.</summary>
        Unknown = 5,
    }
}
