using System.Collections.Generic;

namespace BugseePlugin
{
    /// <summary>Returns the attachments for a report about to be created.</summary>
    /// <param name="report">The report.</param>
    public delegate IList<IBugseeAttachment> BugseeAttachmentsHandler(IBugseeReport report);

    /// <summary>Receives the report <see cref="Bugsee.CreateReport"/> created, or null when none could be created.</summary>
    /// <param name="report">The report, or null.</param>
    public delegate void BugseeExtendedReportCreationHandler(IBugseeExtendedReport? report);
}
