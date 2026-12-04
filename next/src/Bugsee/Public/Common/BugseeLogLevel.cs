namespace BugseePlugin
{
    /// <summary>Level of a log line. Names and values are those of the previous SDK; the native levels are mapped by name.</summary>
    public enum BugseeLogLevel
    {
        /// <summary>Invalid level.</summary>
        Invalid = 0,

        /// <summary>Error.</summary>
        Error = 1,

        /// <summary>Warning.</summary>
        Warning = 2,

        /// <summary>Informational message.</summary>
        Info = 3,

        /// <summary>Debug message.</summary>
        Debug = 4,

        /// <summary>Verbose message.</summary>
        Verbose = 5,
    }
}
