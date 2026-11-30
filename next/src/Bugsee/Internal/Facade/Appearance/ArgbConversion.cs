using System;

namespace BugseePlugin.Internal.Facade.Appearance
{
    /// <summary>ARGB (0xAARRGGBB as an int) to and from the unit-interval components iOS <c>UIColor</c> uses; the platform file only forwards.</summary>
    internal static class ArgbConversion
    {
        public static (double R, double G, double B, double A) ToUnit(int argb) => throw new NotImplementedException();

        /// <summary>Null when a component is not a finite number. Components are clamped to 0..1 and rounded to the nearest byte.</summary>
        public static int? FromUnit(double r, double g, double b, double a) => throw new NotImplementedException();
    }
}
