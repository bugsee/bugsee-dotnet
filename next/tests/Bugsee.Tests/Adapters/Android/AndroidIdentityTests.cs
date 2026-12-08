using System.Collections.Generic;
using System.Linq;
using BugseePlugin.Internal.Identity;
using Xunit;

namespace BugseePlugin.Tests.Adapters.Android;

public class AndroidIdentityTests
{
    [Fact]
    public void ARefinementReplacesTheIdentityAndPushesItNative()
    {
        var h = new Harness();
        var before = h.Identity.Current;
        var old = h.Core.Identity.Refine("1.2.3", "build-9", new Dictionary<string, object?> { ["k"] = "v", ["n"] = 5 });

        Assert.Same(before, old);
        Assert.NotSame(before, h.Identity.Current);
        Assert.Equal("1.2.3", h.Identity.Current.Version);
        var (version, build, context) = Assert.Single(h.Native.Refines);
        Assert.Equal("1.2.3", version);
        Assert.Equal("build-9", build);
        Assert.Equal(new[] { "k" }, context.Keys.ToArray()); // a non-string value is dropped, not stringified
    }

    [Fact]
    public void MissingFactsBecomeUnknownNeverEmpty()
    {
        var h = new Harness();
        h.Core.Identity.Refine(null, "  ", null);
        var (version, build, _) = h.Native.Refines.Single();
        Assert.Equal(WrapperIdentity.Unknown, version);
        Assert.Equal(WrapperIdentity.Unknown, build);
    }

    [Fact]
    public void ASecondRefinementReplacesTheFirstAndTheTypeNeverChanges()
    {
        var h = new Harness();
        h.Core.Identity.Refine("1", "a", null);
        h.Core.Identity.Refine("2", "b", null);
        Assert.Equal(new[] { "1", "2" }, h.Native.Refines.Select(r => r.Version));
        Assert.Equal(WrapperIdentity.TypeString, h.Identity.Current.Type);
    }

    [Fact]
    public void RefiningDoesNotTouchTheChannelOrTheDelegate()
    {
        var h = new Harness();
        h.Core.EnsureStarted();
        var channel = h.Holder.Current;
        h.Core.Identity.Refine("1", "a", null);
        Assert.Same(channel, h.Holder.Current);
        Assert.Equal(1, h.Native.DelegateSets);
    }

    [Fact]
    public void TheNativeTypeSpellingIsComparedExactly()
    {
        var h = new Harness();
        Assert.True(h.Core.Identity.TypeSpellingMatches());
        h.Native.WrapperTypeString = "DOTNET";
        Assert.False(h.Core.Identity.TypeSpellingMatches());
        h.Native.WrapperTypeString = "dotnet ";
        Assert.False(h.Core.Identity.TypeSpellingMatches());
        h.Native.WrapperTypeString = null;
        Assert.False(h.Core.Identity.TypeSpellingMatches());
    }

    [Fact]
    public void PushCurrentResendsWhatIsHeld()
    {
        var h = new Harness();
        h.Core.Identity.Refine("1", "a", null);
        h.Core.Identity.PushCurrent();
        Assert.Equal(2, h.Native.Refines.Count);
        Assert.Equal("1", h.Native.Refines[1].Version);
    }

    [Fact]
    public void AFailedNativePushLeavesTheManagedIdentityUnchanged()
    {
        var h = new Harness();
        var before = h.Identity.Current;
        h.Native.ThrowOnRefine = true;
        Assert.Throws<System.InvalidOperationException>(() => h.Core.Identity.Refine("9", "z", null));
        Assert.Same(before, h.Identity.Current);

        h.Native.ThrowOnRefine = false;
        h.Core.Identity.Refine("9", "z", null);
        Assert.Equal("9", h.Identity.Current.Version);
    }
}
