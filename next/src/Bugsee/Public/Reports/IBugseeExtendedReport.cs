using System.Collections.Generic;

namespace BugseePlugin
{
    /// <summary>
    /// A report created by <see cref="Bugsee.CreateReport"/>: change it, then pass it to <c>Bugsee.Upload(IBugseeExtendedReport)</c>.
    /// Only reports the SDK created can be uploaded.
    /// </summary>
    public interface IBugseeExtendedReport
    {
        /// <summary>Report summary, the title of the report.</summary>
        string? Summary { get; set; }

        /// <summary>Detailed description of the report.</summary>
        string? Description { get; set; }

        /// <summary>Screenshot data in PNG format.</summary>
        byte[]? ScreenshotData { get; set; }

        /// <summary>Custom attributes of the report (string, number or boolean values; others are dropped).</summary>
        IDictionary<string, object>? Attributes { get; set; }

        /// <summary>Labels of the report (blank and duplicate labels are dropped).</summary>
        IList<string>? Labels { get; set; }

        /// <summary>Severity of the report; a value outside the enum is ignored.</summary>
        BugseeSeverityLevel Severity { get; set; }

        /// <summary>Attachments (at most 5 of 3 MiB each are kept). Android only: iOS ignores them.</summary>
        IList<IBugseeAttachment>? Attachments { get; set; }
    }
}
