using System;

namespace BugseePlugin
{
    /// <summary>
    /// Default implementation for the secure rectangle
    /// </summary>
    public sealed class BugseeSecureRect : IBugseeSecureRect
    {
        private readonly int x;
        private readonly int y;
        private readonly int width;
        private readonly int height;

        /// <summary>
        /// Creates new secure rectangle from the provided dimensions
        /// </summary>
        /// <param name="x"></param>
        /// <param name="y"></param>
        /// <param name="width"></param>
        /// <param name="height"></param>
        public BugseeSecureRect(int x, int y, int width, int height)
        {
            this.x = x;
            this.y = y;
            this.width = width;
            this.height = height;
        }

        /// <summary>
        /// Creates new secure rectangle from the provided dimensions
        /// </summary>
        /// <param name="x"></param>
        /// <param name="y"></param>
        /// <param name="width"></param>
        /// <param name="height"></param>
        public BugseeSecureRect(float x, float y, float width, float height) :
            this((int)x, (int)y, (int)width, (int)height)
        {
        }

        /// <summary>
        /// Horizontal offset of the rectangle.
        /// </summary>
        /// <value>The x.</value>
        public int X { get => x; }
        /// <summary>
        /// Vertical offset of the rectangle.
        /// </summary>
        /// <value>The y.</value>
        public int Y { get => y; }
        /// <summary>
        /// Gets the width of the rectangle (for iOS only).
        /// </summary>
        /// <value>The width.</value>
        public int Width { get => width; }
        /// <summary>
        /// Gets the height of the rectangle (for iOS only)
        /// </summary>
        /// <value>The height.</value>
        public int Height { get => height; }
    }
}