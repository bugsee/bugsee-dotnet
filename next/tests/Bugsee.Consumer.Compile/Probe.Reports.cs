// Old-style customer code for the reports area (P5): the previous SDK's names must keep compiling.
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin;

namespace MyApp
{
    internal sealed class ReportHandlerProbe : IBugseeReportHandler
    {
        public ValueTask OnBeforeReportCreatedAsync(IBugseeReportProxy report, CancellationToken cancellationToken)
        {
            report.Summary = "[app] " + report.Summary;
            report.Labels = new[] { "from-handler" };
            return default;
        }

        public ValueTask OnAfterReportCreatedAsync(IBugseeReportProxy report, CancellationToken cancellationToken)
        {
            report.Severity = BugseeSeverityLevel.High;
            report.AddAttachment(new byte[] { 1, 2, 3 }, "bytes.bin");
            report.AddAttachment("/tmp/log.txt", "log", "text/plain");
            return default;
        }
    }

    internal static class ReportsProbe
    {
        internal static async Task Run()
        {
            Bugsee.ShowReport();
            Bugsee.ShowReport("summary", "description", BugseeSeverityLevel.High);
            Bugsee.Upload();
            Bugsee.Upload("summary", "description", BugseeSeverityLevel.Critical);
            Bugsee.Upload("summary", labels: new List<string> { "a" });

            Bugsee.CreateReport(report =>
            {
                if (report == null)
                {
                    return;
                }
                report.Summary = "edited";
                report.Attributes = new Dictionary<string, object> { ["k"] = "v" };
                report.Labels = new List<string> { "x" };
                report.Attachments = new List<IBugseeAttachment> { new BugseeAttachment { Name = "n", DataString = "text" } };
                Bugsee.Upload(report);
            });
            IBugseeExtendedReport? created = await Bugsee.CreateReportAsync();
            if (created != null)
            {
                Bugsee.Upload(created);
            }

            Bugsee.SetReportHandler(new ReportHandlerProbe());
            Bugsee.SetReportHandler(null);
#pragma warning disable CS0618 // old name, still works (obsolete warning allowed by this gate)
            Bugsee.SetAttachmentsHandler(report => new List<IBugseeAttachment> { new BugseeAttachment { Name = report.Type.ToString() } });
#pragma warning restore CS0618
        }
    }
}
