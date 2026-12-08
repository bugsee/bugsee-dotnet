using System;
using System.Globalization;

namespace BugseePlugin
{
    /// <summary>
    /// An ARGB color, one byte per component. Independent of any UI toolkit, so it works on every build (including plain
    /// net8.0, where it is simply a value).
    /// </summary>
    public readonly struct BugseeColor : IEquatable<BugseeColor>
    {
        private readonly uint _argb;

        private BugseeColor(uint argb)
        {
            _argb = argb;
        }

        /// <summary>The empty color: all components zero (transparent black).</summary>
        public static BugseeColor Empty => default;

        /// <summary>Alpha component.</summary>
        public byte A => (byte)(_argb >> 24);

        /// <summary>Red component.</summary>
        public byte R => (byte)(_argb >> 16);

        /// <summary>Green component.</summary>
        public byte G => (byte)(_argb >> 8);

        /// <summary>Blue component.</summary>
        public byte B => (byte)_argb;

        /// <summary>Whether all components are zero.</summary>
        public bool IsEmpty => _argb == 0;

        /// <summary>Creates a color from a packed ARGB integer (alpha in the high byte), as Android and .NET colors are.</summary>
        public static BugseeColor FromArgb(int argb) => new BugseeColor(unchecked((uint)argb));

        /// <summary>Creates a color from its components.</summary>
        public static BugseeColor FromArgb(byte a, byte r, byte g, byte b) =>
            new BugseeColor(((uint)a << 24) | ((uint)r << 16) | ((uint)g << 8) | b);

        /// <summary>The packed ARGB integer (alpha in the high byte).</summary>
        public int ToArgb() => unchecked((int)_argb);

        /// <summary>"#AARRGGBB", upper-case.</summary>
        public string ToHex() => "#" + _argb.ToString("X8", CultureInfo.InvariantCulture);

        /// <summary>"#RRGGBB", upper-case, without alpha (the HTML form).</summary>
        public string ToHtmlHex() => "#" + (_argb & 0xFFFFFF).ToString("X6", CultureInfo.InvariantCulture);

        /// <inheritdoc />
        public bool Equals(BugseeColor other) => _argb == other._argb;

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is BugseeColor other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => _argb.GetHashCode();

        /// <inheritdoc />
        public override string ToString() => ToHex();

        /// <summary>Equality.</summary>
        public static bool operator ==(BugseeColor left, BugseeColor right) => left.Equals(right);

        /// <summary>Inequality.</summary>
        public static bool operator !=(BugseeColor left, BugseeColor right) => !left.Equals(right);
    }
}
