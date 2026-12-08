using System.IO;
using Xunit;

namespace BugseePlugin.Tests.Facade.LifecycleArea;

/// <summary>The stop-discards decision must be stated where the old "one policy, keep" text lived, and nowhere contradicted.</summary>
public class StopDiscardDocTests
{
    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(RepoPaths.NextRoot, Path.Combine(parts)));

    [Fact]
    public void TheChannelReadmeNoLongerSaysItemsProducedAfterAStopAreQueued()
    {
        var doc = Read("src", "Bugsee", "Internal", "Channel", "README.md");
        Assert.DoesNotContain("items produced AFTER a Stop are also queued", doc);
        Assert.DoesNotContain("one policy: keep with the production stamp)", doc);
        Assert.Contains("ProductionGate", doc);
        Assert.Contains("discarded", doc);
    }

    [Fact]
    public void TheHolderSourceNoLongerPromisesAPostStopBurst()
    {
        var src = Read("src", "Bugsee", "Internal", "Channel", "ChannelHolder.cs");
        Assert.DoesNotContain("including those produced after a stop", src);
        Assert.DoesNotContain("flush as a burst at the next Launching", src);
    }

    [Theory]
    [InlineData("docs/facade/p2-lifecycle.md")]
    [InlineData("docs/facade/p3-data.md")]
    [InlineData("docs/facade/capture.md")]
    public void TheFacadeDocsStateTheStopDiscardRules(string path)
    {
        var doc = Read(path.Split('/'));
        Assert.Contains("Stop discards", doc);
    }

    [Fact]
    public void TheLifecycleDocKeepsTheExactRulesAndTheUnverifiedList()
    {
        var doc = Read("docs", "facade", "p2-lifecycle.md");
        foreach (var needle in new[] { "user-initiated", "queued before the stop are dropped", "Begin", "NOT VERIFIED", "Clears are not discarded" })
        {
            Assert.Contains(needle, doc);
        }
    }
}
