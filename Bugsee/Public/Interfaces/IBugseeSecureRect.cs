namespace BugseePlugin
{
    /// <summary>
    /// Secure rectangle used for visual area obscuring
    /// </summary>
    public interface IBugseeSecureRect
    {
        /// <summary>
        /// Horizontal offset of this rectangle
        /// </summary>
        int X { get; }
        /// <summary>
        /// Vertical offset of this rectangle
        /// </summary>
        int Y { get; }
        /// <summary>
        /// Width of this rectangle
        /// </summary>
        int Width { get; }
        /// <summary>
        /// Height of this rectangle
        /// </summary>
        int Height { get; }
    }
}