using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;

namespace BugseePlugin.Internal.Facade.Reports
{
    /// <summary>What the public members of the reports area call. SKELETON (red).</summary>
    internal static class ReportsFacade
    {
        public static void Show(FacadeRuntime runtime, string? summary, string? description, BugseeSeverityLevel? severity, IReadOnlyList<string>? labels)
        {
        }

        public static void Upload(FacadeRuntime runtime, string? summary, string? description, BugseeSeverityLevel? severity, IReadOnlyList<string>? labels)
        {
        }

        public static void UploadExtended(FacadeRuntime runtime, IBugseeExtendedReport? report)
        {
        }

        public static void Create(FacadeRuntime runtime, BugseeExtendedReportCreationHandler? handler)
        {
        }

        public static Task<IBugseeExtendedReport?> CreateAsync(FacadeRuntime runtime, TimeSpan? timeout, CancellationToken cancellationToken) =>
            Task.FromResult<IBugseeExtendedReport?>(null);
    }
}
