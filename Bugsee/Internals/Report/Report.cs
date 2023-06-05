using System;
namespace BugseePlugin.Internals
{
    internal sealed partial class Report : IBugseeReport
    {
        private BugseeIssueType type = BugseeIssueType.Bug;
        private BugseeSeverityLevel severity = BugseeSeverityLevel.High;


        internal Report(BugseeIssueType type, BugseeSeverityLevel severity)
        {
            this.type = type;
            this.severity = severity;
        }


        public BugseeSeverityLevel Severity => severity;

        public BugseeIssueType Type => type;

    }
}
