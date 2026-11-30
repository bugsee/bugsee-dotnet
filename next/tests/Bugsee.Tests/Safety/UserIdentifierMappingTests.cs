using BugseePlugin.Internal.Safety;
using Xunit;

namespace BugseePlugin.Tests.Safety;

public class UserIdentifierMappingTests
{
    [Fact]
    public void EmptyAndNullMapToNoIdentifier()
    {
        Assert.Null(UserIdentifierMapping.ToNative(""));
        Assert.Null(UserIdentifierMapping.ToNative(null));
    }

    [Fact]
    public void RealValuesPassThrough()
    {
        Assert.Equal("u-1", UserIdentifierMapping.ToNative("u-1"));
        Assert.Equal(" ", UserIdentifierMapping.ToNative(" ")); // whitespace is a value, not "clear"
    }

    [Fact]
    public void NullAndEmptyReadBackAsNone()
    {
        Assert.Null(UserIdentifierMapping.FromNative(null));
        Assert.Null(UserIdentifierMapping.FromNative(""));
        Assert.Equal("u-1", UserIdentifierMapping.FromNative("u-1"));
    }
}
