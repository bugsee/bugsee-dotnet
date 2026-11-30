using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Reports;

namespace BugseePlugin
{
    public static partial class Bugsee
    {
        /// <summary>Shows the report dialog, optionally prefilled.</summary>
        /// <param name="summary">Prefilled summary (the title).</param>
        /// <param name="description">Prefilled description.</param>
        /// <param name="severity">Prefilled severity; a value outside the enum ignores the call.</param>
        /// <param name="labels">Labels to attach; a null or empty label ignores the call, duplicates collapse.</param>
        /// <remarks>Without a native SDK: does nothing. Before launch: does nothing. Never throws.</remarks>
        public static void ShowReport(string? summary = null, string? description = null, BugseeSeverityLevel? severity = null, IReadOnlyList<string>? labels = null) =>
            Guard.Run(() => ReportsFacade.Show(FacadeRuntime.Current, summary, description, severity, labels));

        /// <summary>Uploads a report without showing any UI.</summary>
        /// <param name="summary">Report summary (the title).</param>
        /// <param name="description">Report description.</param>
        /// <param name="severity">Severity; a value outside the enum ignores the call.</param>
        /// <param name="labels">Labels to attach; a null or empty label ignores the call, duplicates collapse.</param>
        /// <remarks>Without a native SDK: does nothing. Before launch: does nothing. Never throws.</remarks>
        public static void Upload(string? summary = null, string? description = null, BugseeSeverityLevel? severity = null, IReadOnlyList<string>? labels = null) =>
            Guard.Run(() => ReportsFacade.Upload(FacadeRuntime.Current, summary, description, severity, labels));

        /// <summary>
        /// Uploads a report <see cref="CreateReport"/> created, with your changes. Attachments are limited to 5 files of
        /// 3 MiB each, labels and attributes are validated, an invalid severity is ignored.
        /// </summary>
        /// <param name="report">A report from <see cref="CreateReport"/> or <see cref="CreateReportAsync"/>; anything else is ignored.</param>
        /// <remarks>Without a native SDK: does nothing. Never throws.</remarks>
        public static void Upload(IBugseeExtendedReport report) =>
            Guard.Run(() => ReportsFacade.UploadExtended(FacadeRuntime.Current, report));

        /// <summary>Creates a report you can change and upload. The handler is called exactly once, with null when no report could be created.</summary>
        /// <param name="reportCreationHandler">Receives the report or null. It runs on an SDK thread; if it throws, the exception is dropped.</param>
        /// <remarks>Without a native SDK: the handler is called at once with null. Never throws.</remarks>
        public static void CreateReport(BugseeExtendedReportCreationHandler reportCreationHandler) =>
            Guard.Run(() => ReportsFacade.Create(FacadeRuntime.Current, reportCreationHandler == null ? null : new Action<IBugseeExtendedReport?>(reportCreationHandler)));

        /// <summary>Creates a report you can change and upload.</summary>
        /// <param name="timeout">How long to wait; defaults to 10 seconds.</param>
        /// <param name="cancellationToken">Cancels the wait; the result is then null.</param>
        /// <returns>The report, or null when none could be created, on timeout or cancellation. Never faulted.</returns>
        /// <remarks>Without a native SDK: completes with null. The completion is not marshalled to your synchronization context.</remarks>
        public static Task<IBugseeExtendedReport?> CreateReportAsync(TimeSpan? timeout = null, CancellationToken cancellationToken = default) =>
            Guard.RunAsync(() => ReportsFacade.CreateAsync(FacadeRuntime.Current, timeout, cancellationToken), (IBugseeExtendedReport?)null);

        /// <summary>
        /// Registers the handler that may edit every report around its creation (summary, description, labels, attachments).
        /// There is one handler: this call replaces the previous one, including one set with <see cref="SetAttachmentsHandler"/>.
        /// </summary>
        /// <param name="handler">The handler, or null to remove it. Its exceptions are dropped and the report continues.</param>
        /// <remarks>Without a native SDK: the handler is stored and never invoked. Never throws.</remarks>
        public static void SetReportHandler(IBugseeReportHandler? handler) =>
            Guard.Run(() => ReportsFacade.SetHandler(FacadeRuntime.Current, handler));

        /// <summary>Registers a handler that returns attachments for each report (the previous SDK's form).</summary>
        /// <param name="handler">The handler, or null to remove it.</param>
        /// <remarks>Without a native SDK: the handler is stored and never invoked. Replaces any handler set with <see cref="SetReportHandler"/>. Never throws.</remarks>
        [Obsolete("Use SetReportHandler: IBugseeReportHandler.OnAfterReportCreatedAsync can add attachments and edit the report.", false)]
        public static void SetAttachmentsHandler(BugseeAttachmentsHandler? handler) =>
            Guard.Run(() => ReportsFacade.SetAttachmentsHandler(FacadeRuntime.Current, handler == null ? null : new Func<IBugseeReport, IList<IBugseeAttachment>>(handler)));
    }
}
