namespace BugseePlugin
{
    /// <summary>
    /// An attachment for a report. Give it exactly one source: <see cref="DataPath"/> (a file), <see cref="DataBytes"/>
    /// or <see cref="DataString"/>; when several are set the first of those wins. A report takes at most 5 attachments of
    /// at most 3 MiB each; the rest are dropped.
    /// </summary>
    public interface IBugseeAttachment
    {
        /// <summary>Name of the attachment.</summary>
        string Name { get; set; }

        /// <summary>Name of the file the attachment is downloaded as; defaults to <see cref="Name"/>.</summary>
        string? FileName { get; set; }

        /// <summary>The raw bytes (contents) of the attachment.</summary>
        byte[]? DataBytes { get; set; }

        /// <summary>Path of a file holding the data.</summary>
        string? DataPath { get; set; }

        /// <summary>The attachment's contents as text (sent as UTF-8).</summary>
        string? DataString { get; set; }
    }
}
