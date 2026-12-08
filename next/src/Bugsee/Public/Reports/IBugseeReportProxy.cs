using System.Collections.Generic;

namespace BugseePlugin
{
    /// <summary>
    /// The report a <see cref="IBugseeReportHandler"/> may edit. It is valid until the handler's task completes or the
    /// SDK's deadline passes; after that every setter does nothing and every <c>AddAttachment</c> returns false. No member
    /// throws: a refused edit leaves the report as it was (and warns in an attached debugger).
    /// </summary>
    public interface IBugseeReportProxy
    {
        /// <summary>The report's identifier.</summary>
        string Id { get; }

        /// <summary>Bug, error or crash.</summary>
        BugseeIssueType Type { get; }

        /// <summary>The severity, or null when the report has none. Setting null or a value outside the enum does nothing.</summary>
        BugseeSeverityLevel? Severity { get; set; }

        /// <summary>The summary (title).</summary>
        string? Summary { get; set; }

        /// <summary>The description.</summary>
        string? Description { get; set; }

        /// <summary>The user identifier recorded for the report.</summary>
        string? UserIdentifier { get; set; }

        /// <summary>
        /// The labels. Setting replaces them all at once (one native call); a null or empty label refuses the whole set,
        /// duplicates collapse.
        /// </summary>
        IReadOnlyList<string> Labels { get; set; }

        /// <summary>The custom attributes of the report, read only.</summary>
        IReadOnlyDictionary<string, object> Attributes { get; }

        /// <summary>
        /// Attaches a file. At most 5 attachments of 3 MiB each per report; this library checks the limits before the SDK does (the pinned SDKs, Android 7.7.0 and iOS 7.2.0, enforce the same ones).
        /// </summary>
        /// <param name="path">Full path of an existing file.</param>
        /// <param name="name">The attachment name.</param>
        /// <param name="mimeType">Optional MIME type.</param>
        /// <param name="move">Move the file into the SDK's storage instead of copying it.</param>
        /// <returns>True when attached; false when refused (limit, missing file, bad argument, SDK refusal).</returns>
        bool AddAttachment(string path, string name, string? mimeType = null, bool move = false);

        /// <summary>Attaches bytes, under the same limits as the file overload.</summary>
        /// <param name="data">The contents.</param>
        /// <param name="name">The attachment name.</param>
        /// <returns>True when attached; false when refused.</returns>
        bool AddAttachment(byte[] data, string name);

        /// <summary>Attaches bytes with a MIME type, under the same limits as the file overload.</summary>
        /// <param name="data">The contents.</param>
        /// <param name="name">The attachment name.</param>
        /// <param name="mimeType">The MIME type, or null.</param>
        /// <returns>True when attached; false when refused.</returns>
        bool AddAttachment(byte[] data, string name, string? mimeType);

        /// <summary>Removes every attachment (and frees their slots).</summary>
        void ClearAttachments();
    }
}
