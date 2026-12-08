using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

public class TokenMismatchTests
{
    private const string Built = "1a2b3c4d-0000-4000-8000-000000000001";
    private const string Other = "9f8e7d6c-0000-4000-8000-000000000002";

    [Fact]
    public void Prefix_is_the_first_eight_characters_lower_case_and_trimmed() =>
        Assert.Equal("1a2b3c4d", TokenMismatch.Prefix("  1A2B3C4D-0000-4000-8000-000000000001 "));

    [Fact]
    public void Prefix_of_a_short_or_empty_value_is_what_there_is()
    {
        Assert.Equal("abc", TokenMismatch.Prefix("ABC"));
        Assert.Equal(string.Empty, TokenMismatch.Prefix(null));
    }

    [Fact]
    public void Matching_prefixes_give_no_warning() => Assert.Null(TokenMismatch.Warning("1a2b3c4d", Built.ToUpperInvariant()));

    [Fact]
    public void A_different_runtime_token_warns_with_both_prefixes_and_never_the_full_tokens()
    {
        var w = TokenMismatch.Warning("1a2b3c4d", Other);
        Assert.Equal("Symbols were uploaded for app 1a2b3c4d…. You're launching with 9f8e7d6c…, so crashes won't be symbolicated.", w);
        Assert.DoesNotContain(Other, w);
    }

    [Theory]
    [InlineData(null, Other)]
    [InlineData("", Other)]
    [InlineData("1a2b3c4d", null)]
    [InlineData("1a2b3c4d", "")]
    [InlineData("1a2b3c4d", "   ")]
    public void Nothing_to_compare_gives_no_warning(string? built, string? runtime) => Assert.Null(TokenMismatch.Warning(built, runtime));

    [Fact]
    public void An_all_zero_placeholder_build_token_gives_no_warning() =>
        Assert.Null(TokenMismatch.Warning("00000000", Other));
}
