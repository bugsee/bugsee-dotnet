using System;
using System.Collections.Generic;

namespace BugseePlugin.Internal.Privacy;

/// <summary>
/// The unit the target SDK takes for secure rectangles (workbook 6.3): iOS takes points, Android takes physical
/// pixels. Managed runtimes measure in density-independent units, which equal iOS points and are NOT Android pixels.
/// Not public API; the facade will hide it.
/// </summary>
internal enum NativeUnit
{
    /// <summary>iOS: managed units are already points; the device scale must NOT be applied.</summary>
    Points = 0,
    /// <summary>Android: multiply managed units by the display density before rounding.</summary>
    PhysicalPixels = 1,
}

/// <summary>A rectangle in the managed runtime's (density-independent) units, relative to its surface. r and b are exclusive.</summary>
internal readonly record struct SecureRect(double Left, double Top, double Right, double Bottom);

/// <summary>A rectangle in the native unit, integral. r and b are exclusive (workbook 6.1.1).</summary>
internal readonly record struct IntRect(int Left, int Top, int Right, int Bottom) : IComparable<IntRect>
{
    public int CompareTo(IntRect other)
    {
        var c = Left.CompareTo(other.Left);
        if (c != 0) return c;
        c = Top.CompareTo(other.Top);
        if (c != 0) return c;
        c = Right.CompareTo(other.Right);
        return c != 0 ? c : Bottom.CompareTo(other.Bottom);
    }
}

/// <summary>
/// What the platform adapter reports about one display, read per call (6.3.2): its extent in the NATIVE unit and its
/// device density (pixels per managed unit; on iOS the screen scale, which is deliberately not applied).
/// </summary>
internal readonly record struct DisplayGeometry(double Width, double Height, double Density);

/// <summary>Implemented by the platform binding. Called on every snapshot computation, never cached by the core.
/// The registry calls it OUTSIDE its lock, from whichever thread asks for a snapshot; it may block or hop threads
/// but must not wait for a thread that is itself waiting on a registry call that has not returned.</summary>
internal interface IDisplayMetrics
{
    DisplayGeometry GetGeometry(int displayId);
}

/// <summary>
/// An immutable published set for one display (6.4.1): never mutated after construction, so the SDK can read it from
/// another thread while the registry builds the next one.
/// </summary>
internal sealed class SecureSnapshot
{
    private readonly IntRect[] _rects;

    internal SecureSnapshot(int display, int version, IntRect[] rects)
    {
        Display = display;
        Version = version;
        _rects = rects;
    }

    public int Display { get; }
    public int Version { get; }
    public int Count => _rects.Length;

    /// <summary>A copy; callers cannot reach the snapshot's own array.</summary>
    public IReadOnlyList<IntRect> Rectangles => (IntRect[])_rects.Clone();

    internal IntRect[] RawRects => _rects;
}

/// <summary>
/// Identifies one claim on a surface (6.8.5). A write carrying a token that was released or superseded is ignored.
/// </summary>
internal sealed class LaneToken
{
    internal LaneToken(string surface, long generation)
    {
        Surface = surface;
        Generation = generation;
    }

    public string Surface { get; }
    internal long Generation { get; }
}
