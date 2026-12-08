namespace BugseePlugin
{
    /// <summary>What a view shows when that is not made of child views. Content kinds other than <see cref="None"/> and <see cref="Image"/> are reported as leaves: their inside is never walked.</summary>
    public enum BugseeViewContentKind
    {
        /// <summary>Ordinary view.</summary>
        None = 0,

        /// <summary>An image.</summary>
        Image = 1,

        /// <summary>A web view (its document is never walked).</summary>
        Web = 2,

        /// <summary>A map.</summary>
        Map = 3,

        /// <summary>Custom drawing.</summary>
        Drawing = 4,

        /// <summary>Video or audio playback.</summary>
        Media = 5,

        /// <summary>A native view hosted inside the UI framework.</summary>
        NativeHost = 6,
    }
}
