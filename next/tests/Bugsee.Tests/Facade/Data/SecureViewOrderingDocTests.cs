using System.IO;
using Xunit;

namespace BugseePlugin.Tests.Facade.Data;

/// <summary>
/// iOS secure-view calls are posted by the glue (BGSNetRunOnMain: inline on main, dispatch_async otherwise). The ordering
/// guarantee and its one exception must be written down, and the glue must still be built that way (pin on the glue source).
/// </summary>
public class SecureViewOrderingDocTests
{
    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(RepoPaths.NextRoot, Path.Combine(parts)));

    [Fact]
    public void TheDocStatesTheOrderingGuaranteeAndItsException()
    {
        var doc = Read("docs", "facade", "p3-data.md");
        Assert.Contains("### iOS secure-view ordering", doc);
        Assert.Contains("FIFO", doc);
        Assert.Contains("add and remove posted from one background thread run in call order", doc);
        Assert.Contains("a call made on the main thread runs inline, ahead of an earlier call still queued from another thread", doc);
        Assert.Contains("p3-data-requests.md", doc);
    }

    [Fact]
    public void TheRequestToP1AsksForAlwaysQueuedSecureViewCalls()
    {
        var req = Read("docs", "facade", "p3-data-requests.md");
        Assert.Contains("## To P1 (bindings): secure-view ordering", req);
        Assert.Contains("always dispatch_async", req);
    }

    [Fact]
    public void TheGlueHopIsStillInlineOnMainAndAsyncOtherwise()
    {
        var glue = Read("src", "Bugsee.iOS.Bindings", "glue", "src", "BGSNetBridge.m");
        var start = glue.IndexOf("static void BGSNetRunOnMain(", System.StringComparison.Ordinal);
        Assert.True(start >= 0);
        var body = glue.Substring(start, 260);
        Assert.Contains("[NSThread isMainThread]", body);
        Assert.Contains("dispatch_async(dispatch_get_main_queue(), block)", body);
        Assert.DoesNotContain("dispatch_sync", body);
    }
}
