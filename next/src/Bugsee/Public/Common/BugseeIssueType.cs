namespace BugseePlugin
{
    /// <summary>Kind of issue a report describes. Names and values are those of the previous SDK.</summary>
    public enum BugseeIssueType : byte
    {
        /// <summary>A bug, reported by the user or the app.</summary>
        Bug = 1,

        /// <summary>A handled error.</summary>
        Error = 2,

        /// <summary>A crash.</summary>
        Crash = 3,
    }
}
