using System.Collections.Generic;

namespace BugseePlugin.Internal.Facade.Reports
{
    /// <summary>SKELETON (red).</summary>
    internal sealed class ReportProxy : IBugseeReportProxy
    {
        public ReportProxy(INativeReportProxy native)
        {
        }

        public string Id => "";

        public BugseeIssueType Type => default;

        public BugseeSeverityLevel? Severity { get => null; set { } }

        public string? Summary { get => null; set { } }

        public string? Description { get => null; set { } }

        public string? UserIdentifier { get => null; set { } }

        public IReadOnlyList<string> Labels { get => new string[0]; set { } }

        public IReadOnlyDictionary<string, object> Attributes => new Dictionary<string, object>();

        public bool AddAttachment(string path, string name, string? mimeType = null, bool move = false) => false;

        public bool AddAttachment(byte[] data, string name) => false;

        public bool AddAttachment(byte[] data, string name, string? mimeType) => false;

        public void ClearAttachments()
        {
        }

        public void Seal()
        {
        }
    }
}
