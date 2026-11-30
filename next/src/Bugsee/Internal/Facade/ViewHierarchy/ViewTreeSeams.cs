using System.Collections.Generic;

namespace BugseePlugin.Internal.Facade.ViewHierarchy
{
    /// <summary>How native bounds are written: Android whole pixels, iOS points with two decimals (RN precedent).</summary>
    internal enum BoundsRounding
    {
        Integer = 0,
        TwoDecimals = 1,
    }

    /// <summary>
    /// What the platform probe learned about one native view, in the native tree's own unit and screen space. A probe that
    /// failed for this handle returns <c>Ok = false</c>: the walk handles that as hidden (drop) and as secure (strip).
    /// </summary>
    internal readonly record struct ProbeResult(
        bool Ok,
        bool Attached,
        bool Shown,
        double X,
        double Y,
        double Width,
        double Height,
        float Alpha,
        bool ClipsChildren,
        bool NativeSecure,
        bool WindowSecure,
        string? NativeClass);

    /// <summary>ONE native crossing per walk (phase 2). Implementations catch per handle; an exception that escapes answers the SDK null.</summary>
    internal interface IGeometryProbe
    {
        BoundsRounding Rounding { get; }

        /// <summary>One result per handle, in order.</summary>
        ProbeResult[] Probe(IReadOnlyList<object> handles);
    }

    /// <summary>A monotonic clock in milliseconds; a fake in tests.</summary>
    internal interface IWalkClock
    {
        double NowMs { get; }
    }

    /// <summary>The production clock: a monotonic stopwatch.</summary>
    internal sealed class StopwatchWalkClock : IWalkClock
    {
        public double NowMs => System.Diagnostics.Stopwatch.GetTimestamp() * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
    }

    /// <summary>A registered secure rectangle in the native unit and the same space as the probe. Right and bottom are exclusive.</summary>
    internal readonly record struct ScreenRect(double Left, double Top, double Right, double Bottom);

    /// <summary>The secure rectangles the app registered, all displays. May throw; the walk then treats every node as intersecting.</summary>
    internal interface ISecureRegions
    {
        IReadOnlyList<ScreenRect> Snapshot();
    }

    /// <summary>The caps of one walk (design 6.1). Every stop is marked the same way whatever caused it.</summary>
    internal sealed class ViewTreeLimits
    {
        public static ViewTreeLimits Default { get; } = new ViewTreeLimits();

        public double TimeBudgetMs { get; init; } = 40;
        public int MaxEmitted { get; init; } = 2000;
        public int MaxVisited { get; init; } = 16000;
        public int MaxDepth { get; init; } = 200;
        public int MaxBytes { get; init; } = 512 * 1024;
    }
}
