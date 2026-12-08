using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

public class AppTokenTests
{
    private const string Upper = "1A2B3C4D-0000-4000-8000-000000000001";

    [Theory]
    [InlineData("00000000-0000-4000-8000-000000000001")]
    [InlineData(Upper)]
    [InlineData("  00000000-0000-4000-8000-000000000001\n")]
    public void Valid_uuids_are_accepted_with_surrounding_whitespace_trimmed(string s) => Assert.True(AppToken.IsValid(s));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("nope")]
    [InlineData("00000000000040008000000000000001")]
    [InlineData("{00000000-0000-4000-8000-000000000001}")]
    [InlineData("00000000-0000-4000-8000-00000000000g")]
    [InlineData("00000000-0000-4000-8000-0000000000012")]
    [InlineData("0000 0000-0000-4000-8000-000000000001")]
    public void Everything_else_is_rejected(string? s) => Assert.False(AppToken.IsValid(s));

    [Fact]
    public void Normalize_trims_and_lowercases() =>
        Assert.Equal("1a2b3c4d-0000-4000-8000-000000000001", AppToken.Normalize($" {Upper} "));

    [Fact]
    public void Normalize_of_an_invalid_value_throws() => Assert.Throws<ArgumentException>(() => AppToken.Normalize("nope"));
}
