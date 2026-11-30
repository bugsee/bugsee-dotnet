using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Adapters.Droid;
using BugseePlugin.Internal.Adapters.Ios;
using Xunit;

namespace BugseePlugin.Tests.Facade.ViewHierarchy;

[CollectionDefinition("IosViewHierarchySlot", DisableParallelization = true)]
public sealed class IosViewHierarchySlotCollection
{
}

/// <summary>
/// IosAdapterCore builds <c>new IosDataRequestRouter()</c> (a P2 file), so the router reads the process-wide slot when it has no
/// explicit source. The call is inline and there is no timer.
/// </summary>
[Collection("IosViewHierarchySlot")]
public class IosRouterSlotTests
{
    private sealed class Source : IViewHierarchySource
    {
        public int Calls;

        public void Capture(Action<string?> reply)
        {
            Calls++;
            reply("{\"tree\":1}");
        }
    }

    [Fact]
    public void ARouterBuiltWithoutASourceAnswersFromTheSlotInline()
    {
        var source = new Source();
        IosViewHierarchySlot.Set(source);
        try
        {
            var replies = new List<string?>();
            new IosDataRequestRouter().Handle("vh", replies.Add);
            Assert.Equal(new string?[] { "{\"tree\":1}" }, replies);
            Assert.Equal(1, source.Calls);
        }
        finally
        {
            IosViewHierarchySlot.Set(null);
        }
    }

    [Fact]
    public void AnEmptySlotAnswersNull()
    {
        IosViewHierarchySlot.Set(null);
        var replies = new List<string?>();
        new IosDataRequestRouter().Handle("vh", replies.Add);
        Assert.Equal(new string?[] { null }, replies);
    }

    [Fact]
    public void TheSlotIsReadAtRequestTimeNotAtConstruction()
    {
        var router = new IosDataRequestRouter();
        var source = new Source();
        IosViewHierarchySlot.Set(source);
        try
        {
            var replies = new List<string?>();
            router.Handle("vh", replies.Add);
            Assert.Equal(1, source.Calls);
        }
        finally
        {
            IosViewHierarchySlot.Set(null);
        }
    }

    [Fact]
    public void AnExplicitSourceWinsOverTheSlot()
    {
        var slot = new Source();
        var explicitSource = new Source();
        IosViewHierarchySlot.Set(slot);
        try
        {
            new IosDataRequestRouter(() => explicitSource).Handle("vh", _ => { });
            Assert.Equal(1, explicitSource.Calls);
            Assert.Equal(0, slot.Calls);
        }
        finally
        {
            IosViewHierarchySlot.Set(null);
        }
    }

    [Fact]
    public void OtherDataTypesNeverReachTheSlotSource()
    {
        var source = new Source();
        IosViewHierarchySlot.Set(source);
        try
        {
            var replies = new List<string?>();
            new IosDataRequestRouter().Handle("other", replies.Add);
            Assert.Equal(new string?[] { null }, replies);
            Assert.Equal(0, source.Calls);
        }
        finally
        {
            IosViewHierarchySlot.Set(null);
        }
    }
}
