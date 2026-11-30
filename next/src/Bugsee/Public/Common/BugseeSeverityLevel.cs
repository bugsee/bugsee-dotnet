namespace BugseePlugin
{
    /// <summary>
    /// Severity of an issue. The values are the native SDKs' values, which agree on both platforms (the Android SDK calls
    /// level 1 VeryLow, iOS calls it Low); they cross to native by value, never by position.
    /// </summary>
    public enum BugseeSeverityLevel
    {
        /// <summary>Low.</summary>
        Low = 1,

        /// <summary>Medium.</summary>
        Medium = 2,

        /// <summary>High.</summary>
        High = 3,

        /// <summary>Critical.</summary>
        Critical = 4,

        /// <summary>Blocker.</summary>
        Blocker = 5,
    }
}
