using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

using Bugsee = BugseePlugin.Bugsee;

// Runs against the plain net8.0 facade, which keeps attributes in memory with the same validation as the devices (docs/facade/p3-data.md).
[Collection("static facade")]
public class AttributeSamplesTests : IDisposable
{
    public AttributeSamplesTests() => Bugsee.ClearAllAttributes();

    public void Dispose() => Bugsee.ClearAllAttributes();

    public static IEnumerable<object[]> Samples => AttributeSamples.All.Select(s => new object[] { s });

    [Theory]
    [MemberData(nameof(Samples))]
    public void SetAttribute_returns_what_the_sample_claims(AttributeSample sample)
    {
        Assert.Equal(sample.Accepted, Bugsee.SetAttribute(sample.Name, sample.Value));
    }

    [Fact]
    public void Accepted_values_read_back_and_refused_ones_are_absent()
    {
        foreach (var s in AttributeSamples.All)
        {
            Bugsee.SetAttribute(s.Name, s.Value);
        }
        var all = Bugsee.GetAllAttributes();
        foreach (var s in AttributeSamples.Valid)
        {
            Assert.True(all.ContainsKey(s.Name), s.Key);
        }
        foreach (var s in AttributeSamples.Invalid.Where(i => i.Name.Length > 0))
        {
            Assert.False(all.ContainsKey(s.Name), s.Key);
        }
    }

    [Fact]
    public void Samples_cover_string_integers_floating_point_and_bool_and_more_invalid_than_three_kinds()
    {
        var keys = AttributeSamples.Valid.Select(s => s.Key).ToArray();
        foreach (var k in new[] { "string", "int", "long", "bool", "double" })
        {
            Assert.Contains(k, keys);
        }
        Assert.True(AttributeSamples.Invalid.Count >= 6);
        Assert.Contains(AttributeSamples.Invalid, s => s.Name.Length == 0);
        Assert.Contains(AttributeSamples.Invalid, s => s.Value is double d && double.IsNaN(d));
    }

    [Fact]
    public void Names_and_keys_are_unique_and_every_sample_explains_itself()
    {
        Assert.Equal(AttributeSamples.All.Count, AttributeSamples.All.Select(s => s.Key).Distinct().Count());
        Assert.All(AttributeSamples.All, s =>
        {
            Assert.False(string.IsNullOrWhiteSpace(s.Why));
            Assert.False(string.IsNullOrWhiteSpace(s.ValueText));
            Assert.StartsWith("Bugsee.SetAttribute(", s.CallText);
        });
    }
}

[CollectionDefinition("static facade", DisableParallelization = true)]
public class StaticFacadeCollection
{
}
