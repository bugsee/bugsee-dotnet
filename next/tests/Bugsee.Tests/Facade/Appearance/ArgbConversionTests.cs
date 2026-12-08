using BugseePlugin.Internal.Facade.Appearance;
using Xunit;

namespace BugseePlugin.Tests.Facade.Appearance;

public class ArgbConversionTests
{
    [Fact]
    public void ToUnitSplitsAlphaRedGreenBlue()
    {
        var (r, g, b, a) = ArgbConversion.ToUnit(unchecked((int)0x80FF0000));
        Assert.Equal(1.0, r);
        Assert.Equal(0.0, g);
        Assert.Equal(0.0, b);
        Assert.Equal(128 / 255.0, a, 10);
    }

    [Fact]
    public void ToUnitKeepsEachChannelInItsOwnPosition()
    {
        var (r, g, b, a) = ArgbConversion.ToUnit(0x0A141E28);
        Assert.Equal(20 / 255.0, r, 10);
        Assert.Equal(30 / 255.0, g, 10);
        Assert.Equal(40 / 255.0, b, 10);
        Assert.Equal(10 / 255.0, a, 10);
    }

    [Fact]
    public void EveryByteValueRoundTripsInEveryChannel()
    {
        for (var v = 0; v < 256; v++)
        {
            foreach (var shift in new[] { 0, 8, 16, 24 })
            {
                var argb = unchecked((int)((uint)v << shift));
                var (r, g, b, a) = ArgbConversion.ToUnit(argb);
                Assert.Equal(argb, ArgbConversion.FromUnit(r, g, b, a));
            }
        }
    }

    [Fact]
    public void FromUnitClampsAndRoundsToTheNearestByte()
    {
        Assert.Equal(unchecked((int)0xFF000000), ArgbConversion.FromUnit(-1, -0.5, 0, 2));
        Assert.Equal(unchecked((int)0xFFFFFFFF), ArgbConversion.FromUnit(1.5, 1, 1, 1));
        Assert.Equal(unchecked((int)0x80FF0000), ArgbConversion.FromUnit(1, 0, 0, 0.5)); // 127.5 rounds away from zero
    }

    [Fact]
    public void AHalfByteRoundsAwayFromZeroNotToEven()
    {
        // 126.5 is a tie: away from zero gives 127 (0x7F), to-even would give 126
        Assert.Equal(unchecked((int)0xFF7F0000), ArgbConversion.FromUnit(126.5 / 255.0, 0, 0, 1));
    }

    [Theory]
    [InlineData(double.NaN, 0, 0, 1)]
    [InlineData(0, double.PositiveInfinity, 0, 1)]
    [InlineData(0, 0, double.NegativeInfinity, 1)]
    [InlineData(0, 0, 0, double.NaN)]
    public void ANonFiniteComponentIsNoColor(double r, double g, double b, double a) => Assert.Null(ArgbConversion.FromUnit(r, g, b, a));
}
