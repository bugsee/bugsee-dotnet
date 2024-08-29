using System;
using System.Collections.Generic;
using System.Drawing;

namespace BugseePlugin
{
    public interface IBugseeExtendedReport
    {
        string? Summary { get; set; }

        string? Description { get; set; }

        // Bitmap? Screenshot { get; set; }

        IDictionary<string, object>? Attributes { get; set; }

        IList<string>? Labels { get; set; }

        IList<IBugseeAttachment>? Attachments { get; set; }

        BugseeSeverityLevel Severity { get; set; }
    }
}
