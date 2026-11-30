namespace BugseePlugin
{
    /// <summary>STUB (red commit).</summary>
    public readonly struct BugseeColor
    {
        public static BugseeColor Empty => default;

        public byte A => 0;
        public byte R => 0;
        public byte G => 0;
        public byte B => 0;
        public bool IsEmpty => false;

        public static BugseeColor FromArgb(int argb) => default;

        public static BugseeColor FromArgb(byte a, byte r, byte g, byte b) => default;

        public int ToArgb() => 0;

        public string ToHex() => string.Empty;

        public string ToHtmlHex() => string.Empty;
    }
}
