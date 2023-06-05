using System;


namespace BugseePlugin
{
    /// <summary>
    /// Bugsee issue report attachment
    /// </summary>
    public class BugseeAttachment : IBugseeAttachment
    {
        /// <summary>
        /// Attachment name
        /// </summary>
        /// <value>The name.</value>
        public string Name { get; set; } = "";
        /// <summary>
        /// File name for the attachment
        /// </summary>
        /// <value>The name of the file.</value>
        public string? FileName { get; set; }

        /// <summary>
        /// Represents the raw bytes of the attachment
        /// </summary>
        /// <value>The data bytes.</value>
        public byte[]? DataBytes { get; set; }
        /// <summary>
        /// Full filesystem path to the attachment
        /// </summary>
        /// <value>The data path.</value>
        public string? DataPath { get; set; }
        /// <summary>
        /// Data string representing attachment
        /// </summary>
        /// <value>The data string.</value>
        public string? DataString { get; set; }
    }
}
