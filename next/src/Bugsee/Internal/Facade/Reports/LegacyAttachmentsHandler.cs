using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BugseePlugin.Internal.Facade.Reports
{
    /// <summary>
    /// The previous SDK's <c>SetAttachmentsHandler</c> as a report handler: after creation it asks the old handler
    /// for attachments and adds each through the proxy (so the 5 x 3 MiB limits apply). The attachment's file name is used
    /// as the native name when it has one, else its name. A throwing handler propagates and the runner completes the report.
    /// </summary>
    internal sealed class LegacyAttachmentsHandler : IBugseeReportHandler
    {
        private readonly Func<IBugseeReport, IList<IBugseeAttachment>> _handler;

        public LegacyAttachmentsHandler(Func<IBugseeReport, IList<IBugseeAttachment>> handler) => _handler = handler;

        public ValueTask OnBeforeReportCreatedAsync(IBugseeReportProxy report, CancellationToken cancellationToken) => default;

        public ValueTask OnAfterReportCreatedAsync(IBugseeReportProxy report, CancellationToken cancellationToken)
        {
            var attachments = _handler(new LegacyReport(report.Type, report.Severity ?? BugseeSeverityLevel.Medium));
            if (attachments == null)
            {
                return default;
            }
            foreach (var attachment in attachments)
            {
                if (attachment == null)
                {
                    continue;
                }
                var name = !string.IsNullOrEmpty(attachment.FileName) ? attachment.FileName! : attachment.Name;
                if (!string.IsNullOrEmpty(attachment.DataPath))
                {
                    report.AddAttachment(attachment.DataPath!, name);
                }
                else if (attachment.DataBytes != null)
                {
                    report.AddAttachment(attachment.DataBytes, name);
                }
                else if (attachment.DataString != null)
                {
                    report.AddAttachment(Encoding.UTF8.GetBytes(attachment.DataString), name);
                }
            }
            return default;
        }

        private sealed class LegacyReport : IBugseeReport
        {
            public LegacyReport(BugseeIssueType type, BugseeSeverityLevel severity)
            {
                Type = type;
                Severity = severity;
            }

            public BugseeSeverityLevel Severity { get; }

            public BugseeIssueType Type { get; }
        }
    }
}
