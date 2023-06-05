namespace BugseePlugin
{
    /// <summary>
    /// Attachment for the report
    /// </summary>
    public interface IBugseeAttachment
    {
        /// <summary>
        /// Name of the attachment
        /// </summary>
        string Name { get; set; }
        /// <summary>
        /// Name of the file this attachment will be represented when
        /// downloaded
        /// </summary>
        string? FileName { get; set; }
        /// <summary>
        /// Raw bytes (contents) of the attachment
        /// </summary>
        byte[]? DataBytes { get; set; }
        /// <summary>
        /// Path to the file containing the data to be attached to the report
        /// </summary>
        string? DataPath { get; set; }
        /// <summary>
        /// Attachments contents represented as string
        /// </summary>
        string? DataString { get; set; }
    }
}