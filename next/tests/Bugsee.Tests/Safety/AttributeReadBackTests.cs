using System;
using BugseePlugin.Internal.Safety;
using Xunit;

namespace BugseePlugin.Tests.Safety;

public class AttributeReadBackTests
{
    [Fact]
    public void MatchingStringVerifies()
    {
        Assert.True(AttributeReadBack.Verify("k", "v", () => "v").Verified);
    }

    [Fact]
    public void DroppedValueIsDetected()
    {
        // iOS reports success but dropped the value: the read-back is null.
        var r = AttributeReadBack.Verify("plan", "SECRET", () => null);
        Assert.False(r.Verified);
        Assert.Contains("'plan'", r.Text!);
        Assert.DoesNotContain("SECRET", r.Text!);
    }

    [Fact]
    public void DifferentValueIsDetected()
    {
        Assert.False(AttributeReadBack.Verify("k", "a", () => "b").Verified);
        Assert.False(AttributeReadBack.Verify("k", true, () => false).Verified);
        Assert.False(AttributeReadBack.Verify("k", 1, () => "1").Verified);
    }

    [Fact]
    public void IntegerReadBackAsDoubleMatches()
    {
        Assert.True(AttributeReadBack.Verify("k", 5, () => 5.0).Verified);
        Assert.True(AttributeReadBack.Verify("k", 5L, () => 5).Verified);
    }

    [Fact]
    public void LargeIntegersDoNotCollideThroughDoubleRounding()
    {
        Assert.False(AttributeReadBack.Verify("k", 9007199254740993L, () => 9007199254740992L).Verified);
    }

    [Fact]
    public void ADoubleThatCannotRepresentTheSentIntegerDoesNotVerify()
    {
        Assert.False(AttributeReadBack.Verify("k", 9007199254740993L, () => 9007199254740992.0).Verified);
        Assert.False(AttributeReadBack.Verify("k", 9007199254740992.0, () => 9007199254740993L).Verified);
        Assert.True(AttributeReadBack.Verify("k", 9007199254740992L, () => 9007199254740992.0).Verified);
    }

    [Fact]
    public void AnIntegralDecimalIsComparedExactlyNotThroughDouble()
    {
        Assert.True(AttributeReadBack.Verify("k", 9007199254740993m, () => 9007199254740993L).Verified);
        Assert.False(AttributeReadBack.Verify("k", 9007199254740993m, () => 9007199254740992L).Verified);
    }

    [Fact]
    public void AndroidFloatWideningIsAcceptedOnlyWhenAskedFor()
    {
        var widened = (double)(float)0.1; // 0.10000000149011612
        Assert.Equal(0.10000000149011612, widened);
        Assert.True(AttributeReadBack.Verify("k", 0.1, () => widened, androidFloatWidening: true).Verified);
        Assert.False(AttributeReadBack.Verify("k", 0.1, () => widened, androidFloatWidening: false).Verified);
        // iOS stores a double: 0.1 reads back unchanged.
        Assert.True(AttributeReadBack.Verify("k", 0.1, () => 0.1).Verified);
        // Widening is not a blanket tolerance.
        Assert.False(AttributeReadBack.Verify("k", 0.1, () => 0.2, androidFloatWidening: true).Verified);
    }

    [Fact]
    public void ThrowingReaderReportsClassNameOnly()
    {
        var r = AttributeReadBack.Verify("k", "v", () => throw new InvalidOperationException("token=SECRET"));
        Assert.False(r.Verified);
        Assert.Contains("System.InvalidOperationException", r.Text!);
        Assert.DoesNotContain("SECRET", r.Text!);
    }
}
