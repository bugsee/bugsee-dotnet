using System.Collections.Generic;

namespace BugseePlugin.Internal.Facade.Reports
{
    /// <summary>The <see cref="IBugseeExtendedReport"/> the facade hands out: the managed fields plus the native handle.</summary>
    internal sealed class ExtendedReport : IBugseeExtendedReport
    {
        public ExtendedReport(object handle) => Handle = handle;

        public object Handle { get; }

        public string? Summary { get; set; }

        public string? Description { get; set; }

        public byte[]? ScreenshotData { get; set; }

        public IDictionary<string, object>? Attributes { get; set; }

        public IList<string>? Labels { get; set; }

        public BugseeSeverityLevel Severity { get; set; }

        public IList<IBugseeAttachment>? Attachments { get; set; }
    }
}
