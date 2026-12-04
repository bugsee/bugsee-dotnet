using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Reports;

namespace BugseePlugin.Internal.Facade.Reports
{
    /// <summary>What the public members of the reports area call: argument rules and the neutral-platform note, then the service.</summary>
    internal static class ReportsFacade
    {
        public static void Show(FacadeRuntime runtime, string? summary, string? description, BugseeSeverityLevel? severity, IReadOnlyList<string>? labels)
        {
            var request = Build(summary, description, severity, labels, nameof(Bugsee.ShowReport));
            if (request != null && CanSend(runtime, nameof(Bugsee.ShowReport)))
            {
                runtime.ReportService.Show(request);
            }
        }

        public static void Upload(FacadeRuntime runtime, string? summary, string? description, BugseeSeverityLevel? severity, IReadOnlyList<string>? labels)
        {
            var request = Build(summary, description, severity, labels, nameof(Bugsee.Upload));
            if (request != null && CanSend(runtime, nameof(Bugsee.Upload)))
            {
                runtime.ReportService.Upload(request);
            }
        }

        public static void UploadExtended(FacadeRuntime runtime, IBugseeExtendedReport? report)
        {
            if (report is not ExtendedReport created)
            {
                Guard.InvalidArgument("report", nameof(Bugsee.Upload));
                return;
            }
            if (CanSend(runtime, nameof(Bugsee.Upload)))
            {
                runtime.ReportService.UploadExtended(created);
            }
        }

        public static void Create(FacadeRuntime runtime, Action<IBugseeExtendedReport?>? handler)
        {
            if (handler == null)
            {
                Guard.InvalidArgument("reportCreationHandler", nameof(Bugsee.CreateReport));
                return;
            }

            void Deliver(IBugseeExtendedReport? report) =>
                Guard.Callback(() => { handler(report); return true; }, false, nameof(Bugsee.CreateReport));

            if (!CanSend(runtime, nameof(Bugsee.CreateReport)))
            {
                Deliver(null);
                return;
            }
            runtime.ReportService.Create(Deliver);
        }

        public static Task<IBugseeExtendedReport?> CreateAsync(FacadeRuntime runtime, TimeSpan? timeout, CancellationToken cancellationToken)
        {
            if (timeout.HasValue && timeout.Value <= TimeSpan.Zero)
            {
                Guard.InvalidArgument("timeout", nameof(Bugsee.CreateReportAsync));
                return Task.FromResult<IBugseeExtendedReport?>(null);
            }
            if (!CanSend(runtime, nameof(Bugsee.CreateReportAsync)))
            {
                return Task.FromResult<IBugseeExtendedReport?>(null);
            }
            return runtime.ReportService.CreateAsync(timeout, cancellationToken);
        }

        // Null (after the parameter warning) when the severity or a label is invalid.
        private static ReportRequest? Build(string? summary, string? description, BugseeSeverityLevel? severity, IReadOnlyList<string>? labels, string member)
        {
            int? native = null;
            if (severity.HasValue)
            {
                var value = (int)severity.Value;
                if (value < SeverityRules.Min || value > SeverityRules.Max)
                {
                    Guard.InvalidArgument("severity", member);
                    return null;
                }
                native = value;
            }

            var blank = 0;
            var valid = ReportService.ValidLabels(labels, ref blank);
            if (blank > 0)
            {
                Guard.InvalidArgument("labels", member);
                return null;
            }
            return new ReportRequest(summary ?? "", description ?? "", native, valid);
        }

        private static bool CanSend(FacadeRuntime runtime, string member)
        {
            if (runtime.Recording.Refuse() || !runtime.Reports.IsRunning)
            {
                runtime.NoteDropped(member);
                return false;
            }
            return true;
        }

        public static void SetHandler(FacadeRuntime runtime, IBugseeReportHandler? handler) => runtime.ReportService.SetHandler(handler);

        public static void SetAttachmentsHandler(FacadeRuntime runtime, Func<IBugseeReport, IList<IBugseeAttachment>>? handler) =>
            runtime.ReportService.SetHandler(handler == null ? null : new LegacyAttachmentsHandler(handler));
    }
}
