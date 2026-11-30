using System.Collections.Generic;

namespace BugseePlugin
{
    /// <summary>The previous SDK's attachments handler: returns the attachments to add to a report. See <see cref="Bugsee.SetAttachmentsHandler"/>.</summary>
    /// <param name="report">The report being created.</param>
    /// <returns>The attachments to add.</returns>
    public delegate IList<IBugseeAttachment> BugseeAttachmentsHandler(IBugseeReport report);

    /// <summary>The previous SDK's report-creation callback. See <see cref="Bugsee.CreateReport"/>.</summary>
    /// <param name="report">The new report, or null when none could be created.</param>
    public delegate void BugseeExtendedReportCreationHandler(IBugseeExtendedReport? report);
}
