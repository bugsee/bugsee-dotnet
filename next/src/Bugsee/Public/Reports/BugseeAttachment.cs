namespace BugseePlugin
{
    /// <summary>Default implementation of <see cref="IBugseeAttachment"/>.</summary>
    public class BugseeAttachment : IBugseeAttachment
    {
        /// <summary>Creates an empty attachment.</summary>
        public BugseeAttachment()
        {
        }

        /// <inheritdoc />
        public string Name { get; set; } = "";

        /// <inheritdoc />
        public string? FileName { get; set; }

        /// <inheritdoc />
        public byte[]? DataBytes { get; set; }

        /// <inheritdoc />
        public string? DataPath { get; set; }

        /// <inheritdoc />
        public string? DataString { get; set; }
    }
}
