using System;
using System.Collections.Generic;
using System.Text.Json;
using BugseePlugin.Internal.Safety;
using Xunit;

namespace BugseePlugin.Tests.Safety;

public class JsonPayloadBuilderTests
{
    [Fact]
    public void ExplicitNullIsKept()
    {
        var json = JsonPayloadBuilder.Build(new Dictionary<string, object?> { ["summary"] = null, ["n"] = 1 });
        Assert.Equal("{\"summary\":null,\"n\":1}", json);
    }

    [Fact]
    public void NestedNullsAreKept()
    {
        var json = JsonPayloadBuilder.Build(new Dictionary<string, object?>
        {
            ["patch"] = new Dictionary<string, object?> { ["description"] = null },
        });
        Assert.Equal("{\"patch\":{\"description\":null}}", json);
    }

    [Fact]
    public void LoneSurrogatesAreSanitisedInKeysAndValuesBeforeTextIsBuilt()
    {
        var json = JsonPayloadBuilder.Build(new Dictionary<string, object?> { ["k\uD800"] = "v\uDC00" });
        Assert.Equal("{\"k�\":\"v�\"}", json);
        Assert.False(SurrogateSanitizer.HasLoneSurrogate(json));
    }

    [Fact]
    public void OutputIsValidJsonAndParsesBack()
    {
        var json = JsonPayloadBuilder.Build(new Dictionary<string, object?>
        {
            ["s"] = "quote\" back\\ nl\n tab\t ctl\u0001",
            ["b"] = true,
            ["d"] = 0.1,
            ["big"] = long.MaxValue,
            ["list"] = new object?[] { 1, "two", null },
        });
        using var doc = JsonDocument.Parse(json);
        Assert.Equal("quote\" back\\ nl\n tab\t ctl\u0001", doc.RootElement.GetProperty("s").GetString());
        Assert.Equal(long.MaxValue, doc.RootElement.GetProperty("big").GetInt64());
        Assert.Equal(JsonValueKind.Null, doc.RootElement.GetProperty("list")[2].ValueKind);
    }

    [Fact]
    public void NonFiniteNumbersAreRefusedWithoutEchoing()
    {
        var ex = Assert.Throws<ArgumentException>(() => JsonPayloadBuilder.BuildValue(double.NaN));
        Assert.DoesNotContain("NaN", ex.Message);
    }

    [Fact]
    public void UnsupportedTypeNamesTheTypeOnly()
    {
        var ex = Assert.Throws<ArgumentException>(() => JsonPayloadBuilder.BuildValue(new System.Uri("http://secret.example/token")));
        Assert.Contains("Uri", ex.Message);
        Assert.DoesNotContain("secret", ex.Message);
    }

    [Fact]
    public void KeysThatCollideAfterSanitisationAreRefused()
    {
        var members = new List<KeyValuePair<string, object?>>
        {
            new("a\uD800", 1),
            new("a�", 2),
        };
        Assert.Throws<ArgumentException>(() => JsonPayloadBuilder.Build(members));
    }
}
