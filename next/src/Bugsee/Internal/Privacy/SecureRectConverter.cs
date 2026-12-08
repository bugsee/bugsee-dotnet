using System;

namespace BugseePlugin.Internal.Privacy;

/// <summary>
/// Managed unit to native unit conversion (workbook 6.1.2, 6.3, 6.8.8). Order matters and is fixed:
/// (1) NaN edge or non-finite origin = unknown, served as the display bounds; degenerate (zero or negative size) input is dropped; infinite edges clamp to the display, (2) scale to the native unit (Android: x density, iOS: x 1) and add the
/// surface origin, (3) round OUTWARD: floor l/t, ceil r/b, (4) clamp to the display, right and bottom edges included,
/// (5) drop what became degenerate. Rounding before scaling would reintroduce the sub-pixel gap, so no step rounds
/// before step 3, and no epsilon is applied: a value a hair above an integer rounds outward (over-redaction is the
/// safe direction). Not public API; the facade will hide it.
/// </summary>
internal static class SecureRectConverter
{
    /// <summary>Scale applied to managed units for the given native unit.</summary>
    public static double ScaleFor(NativeUnit unit, double density) => unit == NativeUnit.PhysicalPixels ? density : 1.0;

    public static bool TryConvert(
        SecureRect rect,
        NativeUnit unit,
        DisplayGeometry display,
        double originX,
        double originY,
        out IntRect result)
    {
        result = default;
        if (double.IsNaN(rect.Left) || double.IsNaN(rect.Top) || double.IsNaN(rect.Right) || double.IsNaN(rect.Bottom)
            || !IsFinite(originX) || !IsFinite(originY))
        {
            // Unknown geometry: fail closed and cover the whole display rather than serve nothing.
            result = new IntRect(0, 0, (int)Math.Ceiling(display.Width), (int)Math.Ceiling(display.Height));
            return true;
        }
        // An infinite edge is an unbounded rectangle: it is clamped to the display edge below.
        if (rect.Right <= rect.Left || rect.Bottom <= rect.Top)
        {
            return false;
        }

        var scale = ScaleFor(unit, display.Density);
        var l = Math.Floor(rect.Left * scale + originX);
        var t = Math.Floor(rect.Top * scale + originY);
        var r = Math.Ceiling(rect.Right * scale + originX);
        var b = Math.Ceiling(rect.Bottom * scale + originY);

        var maxW = Math.Ceiling(display.Width);
        var maxH = Math.Ceiling(display.Height);
        l = Clamp(l, maxW);
        r = Clamp(r, maxW);
        t = Clamp(t, maxH);
        b = Clamp(b, maxH);
        if (r <= l || b <= t)
        {
            return false;
        }

        result = new IntRect((int)l, (int)t, (int)r, (int)b);
        return true;
    }

    private static double Clamp(double v, double max) => v < 0 ? 0 : v > max ? max : v;

    private static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
}
