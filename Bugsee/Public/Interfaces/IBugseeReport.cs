using System;


namespace BugseePlugin
{
    /// <summary>
    /// Short Bugsee report representation
    /// </summary>
    public interface IBugseeReport
    {
        /// <summary>
        /// Issue severity level
        /// </summary>
        /// <value>The severity level of issue</value>
        BugseeSeverityLevel Severity { get; }
        /// <summary>
        /// Issue type
        /// </summary>
        /// <value>The type of issue</value>
        BugseeIssueType Type { get; }
    }
}
