using BugseePlugin.Internal.Privacy;
using Xunit;

namespace BugseePlugin.Tests.Privacy;

public class SecureRectConverterTests
{
    private static readonly DisplayGeometry D1 = new(1000, 2000, 1.0);

    private static IntRect Convert(SecureRect r, NativeUnit unit, DisplayGeometry g, double ox = 0, double oy = 0)
    {
        Assert.True(SecureRectConverter.TryConvert(r, unit, g, ox, oy, out var result));
        return result;
    }

    [Fact]
    public void FractionalEdgesRoundOutward()
    {
        // 6.1.2: floor l/t, ceil r/b. Nearest-rounding would give (10,20,31,41).
        Assert.Equal(new IntRect(10, 20, 32, 42), Convert(new SecureRect(10.4, 20.4, 31.4, 41.4), NativeUnit.Points, D1));
        Assert.Equal(new IntRect(10, 20, 31, 41), Convert(new SecureRect(10.9, 20.9, 30.1, 40.1), NativeUnit.Points, D1));
    }

    [Fact]
    public void AndroidScalesToPhysicalPixelsBeforeRounding()
    {
        // 6.3.1: 20.4 dp * 3 = 61.2 px -> ceil 62. Rounding the dp value first (20.4 -> 20 -> 60 px) leaves a
        // 2 px strip along the right edge unredacted, which is where text sits.
        var g = new DisplayGeometry(1080, 2400, 3.0);
        var served = Convert(new SecureRect(10.4, 20.4, 20.4, 30.4), NativeUnit.PhysicalPixels, g);
        Assert.Equal(new IntRect(31, 61, 62, 92), served);
        var roundFirst = new IntRect(
            (int)(System.Math.Round(10.4) * 3), (int)(System.Math.Round(20.4) * 3),
            (int)(System.Math.Round(20.4) * 3), (int)(System.Math.Round(30.4) * 3));
        Assert.True(served.Right > roundFirst.Right && served.Bottom > roundFirst.Bottom);
    }

    [Fact]
    public void IosPointsAreNotScaledEvenWhenDensityIsNotOne()
    {
        // 6.3.3: mock a non-1 scale on iOS, otherwise this passes whether or not the platform check exists.
        var g = new DisplayGeometry(393, 852, 3.0);
        Assert.Equal(new IntRect(10, 20, 30, 40), Convert(new SecureRect(10, 20, 30, 40), NativeUnit.Points, g));
    }

    [Fact]
    public void AndroidDensityChangesBetweenCallsAreHonoured()
    {
        var rect = new SecureRect(10, 10, 20, 20);
        Assert.Equal(new IntRect(10, 10, 20, 20), Convert(rect, NativeUnit.PhysicalPixels, new DisplayGeometry(1000, 1000, 1.0)));
        Assert.Equal(new IntRect(25, 25, 50, 50), Convert(rect, NativeUnit.PhysicalPixels, new DisplayGeometry(1000, 1000, 2.5)));
    }

    [Fact]
    public void DegenerateRectanglesAreDropped()
    {
        foreach (var r in new[]
        {
            new SecureRect(10, 10, 10, 20),     // zero width
            new SecureRect(10, 10, 20, 10),     // zero height
            new SecureRect(20, 10, 10, 20),     // inverted
            new SecureRect(10.5, 10, 10.5, 20), // zero width on a fractional edge must not widen into a pixel
        })
        {
            Assert.False(SecureRectConverter.TryConvert(r, NativeUnit.Points, D1, 0, 0, out _));
        }
    }

    [Fact]
    public void NaNEdgeIsUnknownAndServedAsTheDisplayBounds()
    {
        Assert.Equal(new IntRect(0, 0, 1000, 2000), Convert(new SecureRect(double.NaN, 0, 10, 10), NativeUnit.Points, D1));
        Assert.Equal(new IntRect(0, 0, 1000, 2000), Convert(new SecureRect(0, 0, 10, double.NaN), NativeUnit.Points, D1));
    }

    [Fact]
    public void InfiniteEdgesClampToTheDisplayEdge()
    {
        Assert.Equal(new IntRect(0, 0, 1000, 10), Convert(new SecureRect(0, 0, double.PositiveInfinity, 10), NativeUnit.Points, D1));
        Assert.Equal(new IntRect(0, 5, 20, 2000), Convert(new SecureRect(double.NegativeInfinity, 5, 20, double.PositiveInfinity), NativeUnit.Points, D1));
    }

    [Fact]
    public void RectangleEntirelyBeyondAnInfiniteEdgeIsStillDropped()
    {
        Assert.False(SecureRectConverter.TryConvert(new SecureRect(double.PositiveInfinity, 0, double.PositiveInfinity, 10), NativeUnit.Points, D1, 0, 0, out _));
    }

    [Fact]
    public void NonFiniteOriginServesDisplayBounds()
    {
        Assert.True(SecureRectConverter.TryConvert(new SecureRect(1, 1, 5, 5), NativeUnit.Points, D1, double.NaN, 0, out var r));
        Assert.Equal(new IntRect(0, 0, 1000, 2000), r);
    }

    [Fact]
    public void ClampsEveryEdgeToTheDisplayIncludingTheRightEdge()
    {
        // 6.8.8: the right edge must not exceed the display width (exclusive r), nor the bottom the height.
        Assert.Equal(new IntRect(900, 1900, 1000, 2000), Convert(new SecureRect(900, 1900, 5000, 9000), NativeUnit.Points, D1));
        Assert.Equal(new IntRect(0, 0, 100, 100), Convert(new SecureRect(-50, -50, 100, 100), NativeUnit.Points, D1));
    }

    [Fact]
    public void RectangleEntirelyOffDisplayIsDroppedAfterClamp()
    {
        Assert.False(SecureRectConverter.TryConvert(new SecureRect(1000, 0, 1200, 100), NativeUnit.Points, D1, 0, 0, out _));
        Assert.False(SecureRectConverter.TryConvert(new SecureRect(-100, 0, -1, 100), NativeUnit.Points, D1, 0, 0, out _));
    }

    [Fact]
    public void OriginIsAddedBeforeRounding()
    {
        // iOS modal origin can be fractional points: floor(10.7 + 0.4) = 11 and ceil(30.7 + 0.4) = 32, where rounding
        // the local edge first would give floor(10.7) + 0.4 -> 10 and ceil(30.7) + 0.4 -> 31.
        Assert.Equal(new IntRect(11, 20, 32, 41), Convert(new SecureRect(10.7, 20, 30.7, 40.2), NativeUnit.Points, D1, 0.4, 0.4 + 0.2));
    }

    [Fact]
    public void FractionalDisplayBoundsClampOutward()
    {
        var g = new DisplayGeometry(375.5, 667.5, 2.0);
        Assert.Equal(new IntRect(300, 600, 376, 668), Convert(new SecureRect(300, 600, 5000, 5000), NativeUnit.Points, g));
    }
}
