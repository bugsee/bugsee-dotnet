using System;

namespace BugseePlugin.Internal.Facade.Appearance
{
    /// <summary>ARGB (0xAARRGGBB as an int) to and from the unit-interval components iOS <c>UIColor</c> uses; the platform file only forwards.</summary>
    internal static class ArgbConversion
    {
        public static (double R, double G, double B, double A) ToUnit(int argb)
        {
            var v = unchecked((uint)argb);
            return (((v >> 16) & 0xFF) / 255.0, ((v >> 8) & 0xFF) / 255.0, (v & 0xFF) / 255.0, ((v >> 24) & 0xFF) / 255.0);
        }

        /// <summary>Null when a component is not a finite number. Components are clamped to 0..1 and rounded to the nearest byte.</summary>
        public static int? FromUnit(double r, double g, double b, double a)
        {
            if (!IsFinite(r) || !IsFinite(g) || !IsFinite(b) || !IsFinite(a))
            {
                return null;
            }
            return unchecked((int)((Byte(a) << 24) | (Byte(r) << 16) | (Byte(g) << 8) | Byte(b)));
        }

        private static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        private static uint Byte(double unit) => (uint)Math.Round(Math.Min(1.0, Math.Max(0.0, unit)) * 255.0, MidpointRounding.AwayFromZero);
    }
}
