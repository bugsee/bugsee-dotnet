using BugseePlugin.Internal.Safety;
using Xunit;

namespace BugseePlugin.Tests.Safety;

public class SurrogateSanitizerTests
{
    [Fact]
    public void LoneHighSurrogateBecomesReplacement()
    {
        Assert.Equal("a�b", SurrogateSanitizer.Sanitize("a\uD800b"));
    }

    [Fact]
    public void LoneLowSurrogateBecomesReplacement()
    {
        Assert.Equal("a�b", SurrogateSanitizer.Sanitize("a\uDC00b"));
    }

    [Fact]
    public void TrailingHighSurrogateBecomesReplacement()
    {
        // text.slice(0, n) cutting an emoji in half
        Assert.Equal("ok�", SurrogateSanitizer.Sanitize("ok\uD83D"));
    }

    [Fact]
    public void ValidPairIsKept()
    {
        const string pair = "x😀y"; // U+1F600
        Assert.Equal(pair, SurrogateSanitizer.Sanitize(pair));
    }

    [Fact]
    public void ReversedPairIsTwoLoneSurrogates()
    {
        Assert.Equal("��", SurrogateSanitizer.Sanitize("\uDE00\uD83D"));
    }

    [Fact]
    public void CleanInputIsReturnedUnchanged()
    {
        var s = "plain";
        Assert.Same(s, SurrogateSanitizer.Sanitize(s));
        Assert.Null(SurrogateSanitizer.Sanitize(null));
        Assert.Equal("", SurrogateSanitizer.Sanitize(""));
    }

    [Fact]
    public void ResultIsAlwaysWellFormedUtf16()
    {
        var result = SurrogateSanitizer.Sanitize("\uD800𐀀\uDC00x")!;
        // Round-trips through strict UTF-8 without a replacement or exception.
        var strict = new System.Text.UTF8Encoding(false, true);
        Assert.Equal(result, strict.GetString(strict.GetBytes(result)));
    }
}
