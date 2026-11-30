using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Privacy;

namespace BugseePlugin.Tests.Privacy;

/// <summary>Mutable display metrics so a test can change the density per call (workbook 6.3.2).</summary>
internal sealed class FakeDisplayMetrics : IDisplayMetrics
{
    private readonly Dictionary<int, DisplayGeometry> _byDisplay = new();

    public FakeDisplayMetrics(double width, double height, double density) => _byDisplay[0] = new DisplayGeometry(width, height, density);

    public int Calls { get; private set; }
    public bool Throw { get; set; }

    public void Set(int display, DisplayGeometry g) => _byDisplay[display] = g;

    public DisplayGeometry GetGeometry(int displayId)
    {
        Calls++;
        if (Throw) throw new InvalidOperationException("metrics unavailable");
        return _byDisplay[displayId];
    }
}

internal static class P
{
    public static SecureRect R(double l, double t, double r, double b) => new(l, t, r, b);
    public static IReadOnlyList<SecureRect> L(params SecureRect[] rects) => rects;
}
