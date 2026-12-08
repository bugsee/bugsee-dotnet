namespace BugseePlugin
{
    /// <summary>The severity of a <see cref="BugseeBreadcrumb"/>. Levels cross to the native SDK by name, never by number.</summary>
    public enum BreadcrumbLevel
    {
        /// <summary>Diagnostic detail.</summary>
        Debug = 0,

        /// <summary>Normal information (the default).</summary>
        Info = 1,

        /// <summary>Something unexpected that the app handled.</summary>
        Warning = 2,

        /// <summary>An error.</summary>
        Error = 3,

        /// <summary>A fatal error. iOS has no fatal level and records it as error.</summary>
        Fatal = 4,
    }
}
