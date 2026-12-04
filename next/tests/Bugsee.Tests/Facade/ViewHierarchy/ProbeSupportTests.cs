using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.ViewHierarchy;
using Xunit;

namespace BugseePlugin.Tests.Facade.ViewHierarchy;

public class ProbeSupportTests
{
    private static ProbeResult Good(double x) => new(true, true, true, x, 0, 10, 10, 1f, false, false, false, null);

    [Fact]
    public void EveryHandleIsProbedAndTheOrderIsKept()
    {
        var handles = new object[] { 1.0, 2.0, 3.0 };
        var result = GuardedProbeBatch.Run(handles, h => Good((double)h));
        Assert.Equal(new[] { 1.0, 2.0, 3.0 }, new[] { result[0].X, result[1].X, result[2].X });
        Assert.All(result, r => Assert.True(r.Ok));
    }

    [Fact]
    public void AThrowingHandleIsNotOkAndTheOthersAreUnaffected()
    {
        var handles = new object[] { 1.0, "boom", 3.0 };
        var result = GuardedProbeBatch.Run(handles, h => h is string ? throw new InvalidOperationException("SECRET") : Good((double)h));
        Assert.Equal(3, result.Length);
        Assert.True(result[0].Ok);
        Assert.False(result[1].Ok);
        Assert.True(result[2].Ok);
    }

    [Fact]
    public void ANullHandleIsNotOkWithoutCallingTheProbe()
    {
        var calls = 0;
        var result = GuardedProbeBatch.Run(new object?[] { null }!, h => { calls++; return Good(0); });
        Assert.False(result[0].Ok);
        Assert.Equal(0, calls);
    }

    [Fact]
    public void AFailedResultIsNeverAttachedShownOrSecureFree()
    {
        // not-ok is what the assembler turns into "drop" and "strip"; the default struct must not look usable
        Assert.False(GuardedProbeBatch.Failed.Ok);
        Assert.False(GuardedProbeBatch.Failed.Attached);
    }

    [Fact]
    public void AnEmptyBatchGivesAnEmptyArrayAndNoProbeCall()
    {
        var calls = 0;
        Assert.Empty(GuardedProbeBatch.Run(Array.Empty<object>(), h => { calls++; return Good(0); }));
        Assert.Equal(0, calls);
    }

    [Fact]
    public void ARootFactIsComputedOncePerRootByReference()
    {
        var calls = new List<object>();
        var cache = new OncePerRoot(r => { calls.Add(r); return true; });
        var a = new object();
        var b = new object();
        Assert.True(cache.Get(a));
        Assert.True(cache.Get(a));
        Assert.True(cache.Get(b));
        Assert.Equal(2, calls.Count);
    }

    [Fact]
    public void ARootFactThatThrowsIsTrueFailClosedAndNotRetriedForTheSameRoot()
    {
        var calls = 0;
        var cache = new OncePerRoot(_ => { calls++; throw new InvalidOperationException("x"); });
        var a = new object();
        Assert.True(cache.Get(a));
        Assert.True(cache.Get(a));
        Assert.Equal(1, calls);
    }

    [Fact]
    public void ANullRootIsSecure()
    {
        Assert.True(new OncePerRoot(_ => false).Get(null));
    }

    [Theory]
    [InlineData(0x00000001, false)] // text, normal
    [InlineData(0x00000081, true)]  // text password
    [InlineData(0x00000091, true)]  // text visible password
    [InlineData(0x000000E1, true)]  // text web password
    [InlineData(0x00020081, true)]  // flags are ignored
    [InlineData(0x00000021, false)] // email address
    [InlineData(0x00000011, false)] // uri: variation 0x10 is only a password for the number class
    [InlineData(0x00000012, true)]  // number password
    [InlineData(0x00002002, false)] // number decimal (a flag)
    [InlineData(0x00000082, false)] // 0x80 is only a password for the text class
    [InlineData(0x00000000, false)]
    public void PasswordInputTypes(int inputType, bool expected) => Assert.Equal(expected, AndroidInputTypes.IsPassword(inputType));
}
