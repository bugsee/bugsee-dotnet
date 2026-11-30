namespace BugseePlugin
{
    /// <summary>Short representation of a report, handed to a <c>SetAttachmentsHandler</c>.</summary>
    public interface IBugseeReport
    {
        /// <summary>The severity of the issue (Medium when the SDK had none).</summary>
        BugseeSeverityLevel Severity { get; }

        /// <summary>The type of the issue.</summary>
        BugseeIssueType Type { get; }
    }
}
