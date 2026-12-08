using System;
using BugseePlugin.Internal.Safety;
using Xunit;

namespace BugseePlugin.Tests.Safety;

public class SafeErrorTests
{
    [Fact]
    public void NamesOperationAndClassOnly()
    {
        var text = SafeError.Describe("Setting an attribute", new InvalidOperationException("value=SECRET path=/Users/x"));
        Assert.Equal("Setting an attribute failed (System.InvalidOperationException).", text);
    }

    [Fact]
    public void InnerExceptionMessageIsNotReachable()
    {
        var text = SafeError.Describe("op", new Exception("outer", new Exception("inner SECRET")));
        Assert.DoesNotContain("SECRET", text);
        Assert.DoesNotContain("outer", text);
    }

    [Fact]
    public void NullErrorStillProducesOperationText()
    {
        Assert.Equal("op failed.", SafeError.Describe("op", null));
        Assert.Equal("op failed.", SafeError.Describe("op"));
    }
}
