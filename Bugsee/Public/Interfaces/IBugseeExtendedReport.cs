using System;
using System.Collections.Generic;
using System.Drawing;

namespace BugseePlugin
{
    public interface IBugseeExtendedReport
    {
        /// <summary>
        /// Report summary. This is the title of the report.
        /// </summary>
        string? Summary { get; set; }

        /// <summary>
        /// Detailed description of the report.
        /// </summary>
        string? Description { get; set; }

        /// <summary>
        /// Screenshot data in PNG format.
        /// </summary>
        byte[]? ScreenshotData { get; set; }

        /// <summary>
        /// Custom attributes to attach to the report.
        /// </summary>
        IDictionary<string, object>? Attributes { get; set; }

        /// <summary>
        /// Set of labels to attach to the report.
        /// </summary>
        IList<string>? Labels { get; set; }

        /// <summary>
        /// Severity level of the report.
        /// </summary>
        BugseeSeverityLevel Severity { get; set; }

        /// <summary>
        /// Set of attachments to attach to the report. Android only.
        /// </summary>
        IList<IBugseeAttachment>? Attachments { get; set; }
    }
}
