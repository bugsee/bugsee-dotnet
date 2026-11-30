namespace BugseePlugin
{
    /// <summary>
    /// A rectangle whose pixels are hidden in recordings and screenshots. The unit is the density-independent unit of the
    /// platform: dp on Android, points on iOS (the SDK converts to pixels). The origin is the top-left corner of the
    /// screen (the app window).
    /// </summary>
    public interface IBugseeSecureRect
    {
        /// <summary>Horizontal offset of the left edge.</summary>
        int X { get; }

        /// <summary>Vertical offset of the top edge.</summary>
        int Y { get; }

        /// <summary>Width; must be greater than zero.</summary>
        int Width { get; }

        /// <summary>Height; must be greater than zero.</summary>
        int Height { get; }
    }
}
