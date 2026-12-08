namespace BugseePlugin
{
    /// <summary>The default <see cref="IBugseeSecureRect"/>: an immutable rectangle in dp (Android) or points (iOS).</summary>
    public sealed class BugseeSecureRect : IBugseeSecureRect
    {
        /// <summary>Creates a secure rectangle.</summary>
        /// <param name="x">Horizontal offset of the left edge.</param>
        /// <param name="y">Vertical offset of the top edge.</param>
        /// <param name="width">Width; must be greater than zero to take effect.</param>
        /// <param name="height">Height; must be greater than zero to take effect.</param>
        public BugseeSecureRect(int x, int y, int width, int height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        /// <summary>Creates a secure rectangle from floating point values (each is truncated toward zero, as before).</summary>
        /// <param name="x">Horizontal offset of the left edge.</param>
        /// <param name="y">Vertical offset of the top edge.</param>
        /// <param name="width">Width.</param>
        /// <param name="height">Height.</param>
        public BugseeSecureRect(float x, float y, float width, float height)
            : this((int)x, (int)y, (int)width, (int)height)
        {
        }

        /// <inheritdoc />
        public int X { get; }

        /// <inheritdoc />
        public int Y { get; }

        /// <inheritdoc />
        public int Width { get; }

        /// <inheritdoc />
        public int Height { get; }
    }
}
