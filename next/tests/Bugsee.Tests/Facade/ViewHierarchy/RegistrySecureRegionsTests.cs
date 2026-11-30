using System;
using System.Collections.Generic;
using System.Linq;
using BugseePlugin.Internal.Facade.ViewHierarchy;
using BugseePlugin.Internal.Privacy;
using Xunit;

namespace BugseePlugin.Tests.Facade.ViewHierarchy;

/// <summary>The ISecureRegions adapter over the registry snapshots (every display, same unit as the probe).</summary>
public class RegistrySecureRegionsTests
{
    private static SecureSnapshot Snap(int display, params IntRect[] rects) => new(display, 1, rects);

    [Fact]
    public void RectanglesOfEveryDisplayAreReturnedAsScreenRects()
    {
        var map = new Dictionary<int, SecureSnapshot>
        {
            [0] = Snap(0, new IntRect(1, 2, 3, 4)),
            [2] = Snap(2, new IntRect(10, 20, 30, 40), new IntRect(5, 6, 7, 8)),
        };
        var regions = new RegistrySecureRegions(() => new[] { 0, 2 }, d => map[d]);

        var result = regions.Snapshot();

        Assert.Equal(
            new[] { new ScreenRect(1, 2, 3, 4), new ScreenRect(10, 20, 30, 40), new ScreenRect(5, 6, 7, 8) },
            result.ToArray());
    }

    [Fact]
    public void NoDisplaysAndNoRectanglesGiveAnEmptyList()
    {
        Assert.Empty(new RegistrySecureRegions(() => Array.Empty<int>(), d => Snap(d)).Snapshot());
        Assert.Empty(new RegistrySecureRegions(() => new[] { 0 }, d => Snap(d)).Snapshot());
    }

    [Fact]
    public void ADisplayThatCannotBeReadMakesTheCallThrowSoTheWalkFailsClosed()
    {
        var regions = new RegistrySecureRegions(() => new[] { 0, 1 }, d => d == 1 ? throw new InvalidOperationException("x") : Snap(d, new IntRect(1, 1, 2, 2)));
        Assert.Throws<InvalidOperationException>(() => regions.Snapshot());
    }

    [Fact]
    public void ADisplayListThatCannotBeReadMakesTheCallThrow()
    {
        var regions = new RegistrySecureRegions(() => throw new InvalidOperationException("x"), d => Snap(d));
        Assert.Throws<InvalidOperationException>(() => regions.Snapshot());
    }
}
