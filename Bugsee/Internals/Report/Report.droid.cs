using System;

namespace BugseePlugin.Internals
{
    internal sealed partial class Report : IBugseeReport
    {
		public static Report FromNative(Com.Bugsee.Library.Attachment.Report report)
		{
			var type = Utils.ParseIssueType(report?.Type?.Name() ?? "Bug");
			var severity = report?.Severity != null
				? Utils.FromNativeSeverity(report.Severity)
				: BugseeSeverityLevel.Low;

			return new Report(type, severity);
		}
	}
}
