using System;
using System.Drawing;
using System.Collections.Generic;

namespace BugseePlugin.Internals
{
    internal sealed partial class ExtendedReport : IBugseeExtendedReport
    {
        internal object? NativeObject { get; set; }

        public string? Summary { get; set; }
        public string? Description { get; set; }
        public byte[]? ScreenshotData { get; set; }
        public IDictionary<string, object>? Attributes { get; set; }
        public IList<string>? Labels { get; set; }
        public IList<IBugseeAttachment>? Attachments { get; set; }
        public BugseeSeverityLevel Severity { get; set; }
    }
}
