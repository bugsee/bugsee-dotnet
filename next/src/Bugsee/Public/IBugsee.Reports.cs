using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace BugseePlugin
{
    public partial interface IBugsee
    {
        /// <summary>See <see cref="Bugsee.ShowReport"/>.</summary>
        void ShowReport(string? summary = null, string? description = null, BugseeSeverityLevel? severity = null, IReadOnlyList<string>? labels = null);

        /// <summary>See <see cref="Bugsee.Upload(string?, string?, BugseeSeverityLevel?, IReadOnlyList{string}?)"/>.</summary>
        void Upload(string? summary = null, string? description = null, BugseeSeverityLevel? severity = null, IReadOnlyList<string>? labels = null);

        /// <summary>See <see cref="Bugsee.Upload(IBugseeExtendedReport)"/>.</summary>
        void Upload(IBugseeExtendedReport report);

        /// <summary>See <see cref="Bugsee.CreateReport"/>.</summary>
        void CreateReport(BugseeExtendedReportCreationHandler reportCreationHandler);

        /// <summary>See <see cref="Bugsee.CreateReportAsync"/>.</summary>
        Task<IBugseeExtendedReport?> CreateReportAsync(TimeSpan? timeout = null, CancellationToken cancellationToken = default);
    }
}

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class BugseeInstance
    {
        public void ShowReport(string? summary = null, string? description = null, BugseeSeverityLevel? severity = null, IReadOnlyList<string>? labels = null) =>
            Bugsee.ShowReport(summary, description, severity, labels);

        public void Upload(string? summary = null, string? description = null, BugseeSeverityLevel? severity = null, IReadOnlyList<string>? labels = null) =>
            Bugsee.Upload(summary, description, severity, labels);

        public void Upload(IBugseeExtendedReport report) => Bugsee.Upload(report);

        public void CreateReport(BugseeExtendedReportCreationHandler reportCreationHandler) => Bugsee.CreateReport(reportCreationHandler);

        public Task<IBugseeExtendedReport?> CreateReportAsync(TimeSpan? timeout = null, CancellationToken cancellationToken = default) =>
            Bugsee.CreateReportAsync(timeout, cancellationToken);
    }
}
