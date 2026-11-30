using System.Collections;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Data;
using Xunit;

namespace BugseePlugin.Tests.Facade.Data;

/// <summary>The deep, validated copy used for event parameters and breadcrumb data (plan C1: 16 levels, 2^63, finite).</summary>
public class PayloadCopierTests
{
    private static Dictionary<string, object?> Nest(int levels)
    {
        // levels == 1 means the top-level dictionary itself holds only a scalar
        var innermost = new Dictionary<string, object?> { ["leaf"] = 1 };
        var current = innermost;
        for (var i = 1; i < levels; i++)
        {
            current = new Dictionary<string, object?> { ["n"] = current };
        }
        return current;
    }

    [Fact]
    public void NullIsAnEmptyPayloadThatValidates()
    {
        Assert.True(PayloadCopier.TryCopy(null, out var copy));
        Assert.Null(copy);
    }

    [Fact]
    public void AFlatPayloadIsCopiedNotShared()
    {
        var source = new Dictionary<string, object?> { ["s"] = "x", ["b"] = true, ["i"] = 3, ["d"] = 1.5, ["n"] = null };
        Assert.True(PayloadCopier.TryCopy(source, out var copy));
        Assert.NotSame(source, copy);
        Assert.Equal(5, copy!.Count);
        Assert.Equal("x", copy["s"]);
        Assert.Equal(true, copy["b"]);
        Assert.Equal(3, copy["i"]);
        Assert.Equal(1.5, copy["d"]);
        Assert.Null(copy["n"]);
        source["s"] = "changed";
        Assert.Equal("x", copy["s"]);
    }

    [Fact]
    public void NestedDictionariesAndListsAreCopiedDeeply()
    {
        var inner = new Dictionary<string, object?> { ["k"] = "v" };
        var list = new List<object?> { 1, "two", inner };
        var source = new Dictionary<string, object?> { ["list"] = list, ["obj"] = inner };
        Assert.True(PayloadCopier.TryCopy(source, out var copy));
        inner["k"] = "mutated";
        list.Add(99);
        var copiedList = Assert.IsAssignableFrom<IReadOnlyList<object?>>(copy!["list"]);
        Assert.Equal(3, copiedList.Count);
        var copiedInner = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(copiedList[2]);
        Assert.Equal("v", copiedInner["k"]);
        Assert.Equal("v", Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(copy["obj"])["k"]);
    }

    [Fact]
    public void ANonGenericDictionaryWithStringKeysAndAnArrayAreSupported()
    {
        var legacy = new Hashtable { ["a"] = 1 };
        var source = new Dictionary<string, object?> { ["h"] = legacy, ["arr"] = new[] { 1, 2, 3 } };
        Assert.True(PayloadCopier.TryCopy(source, out var copy));
        Assert.Equal(1, Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(copy!["h"])["a"]);
        Assert.Equal(3, Assert.IsAssignableFrom<IReadOnlyList<object?>>(copy["arr"]).Count);
    }

    [Fact]
    public void ANonStringKeyIsRejected()
    {
        var source = new Dictionary<string, object?> { ["h"] = new Hashtable { [1] = "x" } };
        Assert.False(PayloadCopier.TryCopy(source, out var copy));
        Assert.Null(copy);
    }

    [Fact]
    public void SixteenLevelsPassAndSeventeenFail()
    {
        Assert.True(PayloadCopier.TryCopy(Nest(16), out _));
        Assert.False(PayloadCopier.TryCopy(Nest(17), out var copy));
        Assert.Null(copy);
    }

    [Fact]
    public void NestedListsAreLimitedToTheSameDepthAsDictionaries()
    {
        static List<object?> Lists(int levels)
        {
            var current = new List<object?> { 1 };
            for (var i = 1; i < levels; i++)
            {
                current = new List<object?> { current };
            }
            return current;
        }

        // the top-level dictionary is level 1, so a list chain of 15 reaches level 16
        Assert.True(PayloadCopier.TryCopy(new Dictionary<string, object?> { ["l"] = Lists(15) }, out _));
        Assert.False(PayloadCopier.TryCopy(new Dictionary<string, object?> { ["l"] = Lists(16) }, out _));
        Assert.False(PayloadCopier.TryCopy(new Dictionary<string, object?> { ["l"] = Lists(500) }, out _));
    }

    [Fact]
    public void ACycleIsRejectedNotFollowedForever()
    {
        var a = new Dictionary<string, object?>();
        a["self"] = a;
        Assert.False(PayloadCopier.TryCopy(a, out _));
        var list = new List<object?>();
        list.Add(list);
        Assert.False(PayloadCopier.TryCopy(new Dictionary<string, object?> { ["l"] = list }, out _));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(9.3e18)]
    public void ANonFiniteOrTooLargeNumberRejectsThePayload(double bad)
    {
        Assert.False(PayloadCopier.TryCopy(new Dictionary<string, object?> { ["x"] = bad }, out _));
        Assert.False(PayloadCopier.TryCopy(new Dictionary<string, object?> { ["x"] = new List<object?> { 1, bad } }, out _));
    }

    [Fact]
    public void AnIntegerAtTwoToThe63IsRejectedAndOneBelowIsAccepted()
    {
        Assert.False(PayloadCopier.TryCopy(new Dictionary<string, object?> { ["x"] = 9223372036854775808UL }, out _));
        Assert.True(PayloadCopier.TryCopy(new Dictionary<string, object?> { ["x"] = long.MaxValue }, out _));
    }

    [Fact]
    public void AnUnsupportedValueTypeRejectsThePayload()
    {
        Assert.False(PayloadCopier.TryCopy(new Dictionary<string, object?> { ["x"] = new object() }, out _));
        Assert.False(PayloadCopier.TryCopy(new Dictionary<string, object?> { ["x"] = System.DateTime.UnixEpoch }, out _));
    }

    [Fact]
    public void AnEmptyKeyIsRejected()
    {
        Assert.False(PayloadCopier.TryCopy(new Dictionary<string, object?> { [""] = 1 }, out _));
    }

    [Fact]
    public void LoneSurrogatesAreReplacedInKeysAndValuesAndCollisionsAreRejected()
    {
        Assert.True(PayloadCopier.TryCopy(new Dictionary<string, object?> { ["k\uD800"] = "v\uDC00" }, out var copy));
        Assert.Equal("v�", copy!["k�"]);
        Assert.False(PayloadCopier.TryCopy(new Dictionary<string, object?> { ["k\uD800"] = 1, ["k\uDC00"] = 2 }, out _));
    }

    [Fact]
    public void MoreThanTheNodeCapIsRejected()
    {
        var big = new List<object?>();
        for (var i = 0; i < PayloadCopier.MaxNodes; i++)
        {
            big.Add(i);
        }
        Assert.False(PayloadCopier.TryCopy(new Dictionary<string, object?> { ["l"] = big }, out _));
        big.RemoveRange(0, 10);
        Assert.True(PayloadCopier.TryCopy(new Dictionary<string, object?> { ["l"] = big }, out _));
    }
}
