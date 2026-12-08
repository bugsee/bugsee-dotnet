using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Lifecycle;
using Xunit;

namespace BugseePlugin.Tests.Facade.LifecycleArea;

/// <summary>A failed or throwing native value lookup (e.g. FrameRate/VideoQuality by reflection) drops only that option, never the launch.</summary>
public class AndroidOptionMapTests
{
    private static AndroidNativeOption Opt(string key, NativeEnumKind? kind = null) =>
        new(key, kind == null ? AndroidOptionValueKind.Int : AndroidOptionValueKind.Enum, 1, kind);

    [Fact]
    public void A_throwing_conversion_drops_only_that_option()
    {
        var map = AndroidOptionMap.Build(
            new[] { Opt("a"), Opt("b", NativeEnumKind.FrameRate), Opt("c") },
            o => o.EnumKind == NativeEnumKind.FrameRate ? throw new InvalidOperationException("class not found") : o.Key.ToUpperInvariant());

        Assert.Equal(new Dictionary<string, string> { ["a"] = "A", ["c"] = "C" }, map);
    }

    [Fact]
    public void A_null_conversion_drops_only_that_option()
    {
        var map = AndroidOptionMap.Build(new[] { Opt("a"), Opt("b") }, o => o.Key == "a" ? null : o.Key);

        Assert.Equal(new Dictionary<string, string> { ["b"] = "b" }, map);
    }
}
