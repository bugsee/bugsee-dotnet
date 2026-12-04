using System.Linq;
using System.Text.Json;
using Xunit;
using static BugseePlugin.Tests.Facade.ViewHierarchy.WalkHarness;

namespace BugseePlugin.Tests.Facade.ViewHierarchy;

/// <summary>Design 5.1 and 5.3: what is not on screen is not reported (managed flags, native probe, clip).</summary>
public class ManagedTreePruningTests
{
    private static string[] Names(JsonElement root) =>
        All(root).Select(n => n.GetProperty("class_name").GetString()!).Skip(2).ToArray(); // skip application and window

    private static string[] Run(WalkHarness h, params FakeNode[] kids) => Names(Parse(h.Run(Window(kids))));

    // ---- managed flags ----

    [Fact]
    public void AHiddenNodeIsDroppedWithItsSubtreeAndItsIdentifiersAreNeverRead()
    {
        var h = new WalkHarness();
        var inner = new FakeNode("Inner") { Automation = "innerId" };
        var hidden = new FakeNode("Hidden") { Visible = false, Automation = "hiddenId", Style = "hiddenName" }.Add(inner);
        Assert.Equal(new[] { "Kept" }, Run(h, hidden, new FakeNode("Kept")));
        Assert.Equal(0, hidden.Reads("AutomationId"));
        Assert.Equal(0, hidden.Reads("StyleId"));
        Assert.Equal(0, hidden.Reads("Children"));
        Assert.Equal(0, inner.Reads("AutomationId"));
    }

    [Theory]
    [InlineData(0.0, false)]
    [InlineData(0.001, false)]
    [InlineData(-1.0, false)]
    [InlineData(0.002, true)]
    [InlineData(1.0, true)]
    public void ManagedOpacityAtOrBelowAThousandthIsInvisible(double opacity, bool kept)
    {
        var h = new WalkHarness();
        var n = new FakeNode("N") { OpacityValue = opacity, Automation = "id" };
        var names = Run(h, n);
        Assert.Equal(kept, names.Contains("N"));
        if (!kept) Assert.Equal(0, n.Reads("AutomationId"));
    }

    [Theory]
    [InlineData(BugseeViewNodeKind.Page)]
    [InlineData(BugseeViewNodeKind.Layout)]
    [InlineData(BugseeViewNodeKind.View)]
    public void ANodeWithoutAViewIsNotOnScreenUnlessItIsAComposite(BugseeViewNodeKind kind)
    {
        var h = new WalkHarness();
        var n = new FakeNode("NoView", kind) { Handle = null }.Add(new FakeNode("Child"));
        Assert.Empty(Run(h, n));
    }

    // ---- native probe ----

    [Fact]
    public void TheProbeIsCalledOnceForTheWholeWalkWithOnlyTheHandlesOfNodesThatSurvivedTheManagedPrune()
    {
        var h = new WalkHarness();
        var many = Enumerable.Range(0, 50).Select(i => new FakeNode("N" + i)).ToArray();
        var hidden = new FakeNode("H") { Visible = false }.Add(new FakeNode("HC"));
        var shell = new FakeNode("Shell", BugseeViewNodeKind.Composite) { Handle = null }.Add(new FakeNode("InShell"));
        Parse(h.Run(Window(many.Concat(new[] { hidden, shell }).ToArray())));
        Assert.Equal(1, h.Probe.Calls);
        Assert.Equal(1 + 50 + 1, h.Probe.HandlesSeen); // window + 50 + the shell's child
    }

    [Fact]
    public void NoHandlesMeansNoCrossing()
    {
        var h = new WalkHarness();
        var shell = new FakeNode("S", BugseeViewNodeKind.Composite) { Handle = null };
        Assert.Null(h.Run(shell));
        Assert.Equal(0, h.Probe.Calls);
    }

    [Fact]
    public void ANodeTheProbeSaysIsNotAttachedIsDroppedWithItsSubtree()
    {
        var h = new WalkHarness();
        Assert.Equal(new[] { "Kept" }, Run(h, new FakeNode("Detached") { Attached = false }.Add(new FakeNode("C")), new FakeNode("Kept")));
    }

    [Fact]
    public void ANodeTheProbeSaysIsNotShownIsDroppedWithItsSubtree()
    {
        var h = new WalkHarness();
        Assert.Equal(new[] { "Kept" }, Run(h, new FakeNode("NotShown") { Shown = false }.Add(new FakeNode("C")), new FakeNode("Kept")));
    }

    [Theory]
    [InlineData(0f, false)]
    [InlineData(0.001f, false)]
    [InlineData(0.01f, true)]
    public void NativeAlphaAtOrBelowAThousandthDropsTheNodeEvenWhenManagedSaysOpaque(float alpha, bool kept)
    {
        var h = new WalkHarness();
        Assert.Equal(kept, Run(h, new FakeNode("A") { Alpha = alpha }).Contains("A"));
    }

    [Fact]
    public void AFailedProbeForOneNodeDropsOnlyThatSubtree()
    {
        var h = new WalkHarness();
        Assert.Equal(new[] { "Kept" }, Run(h, new FakeNode("Failed") { ProbeOk = false }.Add(new FakeNode("C")), new FakeNode("Kept")));
    }

    // ---- clip ----

    [Fact]
    public void APageOutsideTheWindowIsDroppedWithItsSubtree()
    {
        var h = new WalkHarness();
        var back = new FakeNode("BackStackPage", BugseeViewNodeKind.Page).At(-1080, 0, 1080, 2400).Add(new FakeNode("InBack").At(-1000, 0, 100, 100));
        var flyout = new FakeNode("ClosedFlyout", BugseeViewNodeKind.Page).At(1080, 0, 800, 2400);
        Assert.Equal(new[] { "Current" }, Run(h, back, flyout, new FakeNode("Current", BugseeViewNodeKind.Page).At(0, 0, 1080, 2400)));
    }

    [Fact]
    public void ANonClippingNodeOutsideTheWindowIsNotEmittedButAChildThatIsBackOnScreenIs()
    {
        var h = new WalkHarness();
        var back = new FakeNode("Back").At(0, 0, 50, 50);
        var off = new FakeNode("OffScreenWrapper").At(5000, 5000, 10, 10).Add(back);
        Assert.Equal(new[] { "Back" }, Run(h, off));
    }

    [Fact]
    public void ReEmergedDescendantsAttachToTheNearestEmittedAncestor()
    {
        var h = new WalkHarness();
        var back = new FakeNode("Back").At(0, 0, 50, 50);
        var off = new FakeNode("Off").At(5000, 5000, 10, 10).Add(back);
        var page = new FakeNode("Page", BugseeViewNodeKind.Page).At(0, 0, 1080, 2400).Add(off);
        var root = Parse(h.Run(Window(page)));
        var p = Subitems(Subitems(root).Single()).Single();
        Assert.Equal("Back", Subitems(p).Single().GetProperty("class_name").GetString());
        Assert.Equal(new[] { "0", "1", "2", "3" }, All(root).Select(n => n.GetProperty("id").GetString()).ToArray());
    }

    [Fact]
    public void ANonClippingParentDoesNotClipItsChildren()
    {
        var h = new WalkHarness();
        var translated = new FakeNode("Translated").At(500, 500, 100, 100);
        var parent = new FakeNode("Parent") { Clips = false }.At(0, 0, 100, 100).Add(translated);
        Assert.Equal(new[] { "Parent", "Translated" }, Run(h, parent));
    }

    [Fact]
    public void AClippingParentClipsItsChildrenAndAScrollViewDropsWhatScrolledOut()
    {
        var h = new WalkHarness();
        var inside = new FakeNode("Inside").At(0, 0, 100, 50);
        var scrolledOut = new FakeNode("ScrolledOut").At(0, 600, 100, 50).Add(new FakeNode("DeepInScrolledOut").At(0, 600, 10, 10));
        var scroll = new FakeNode("Scroll") { Clips = true }.At(0, 0, 100, 300).Add(inside, scrolledOut);
        Assert.Equal(new[] { "Scroll", "Inside" }, Run(h, scroll));
    }

    [Fact]
    public void ANodeThatOnlyTouchesTheClipEdgeIsOutside()
    {
        var h = new WalkHarness();
        var touching = new FakeNode("Touching") { Clips = true }.At(1080, 0, 10, 10);
        var inside = new FakeNode("Inside").At(1079, 0, 10, 10);
        Assert.Equal(new[] { "Inside" }, Run(h, touching, inside));
    }

    [Fact]
    public void ANodeWhoseRectIsUnknownIsTreatedAsInsideTheClip()
    {
        var h = new WalkHarness();
        Assert.Equal(new[] { "Unknown" }, Run(h, new FakeNode("Unknown").At(double.NaN, 0, 10, 10)));
    }

    [Fact]
    public void ACompositeDoesNotChangeTheClipOfItsChildren()
    {
        var h = new WalkHarness();
        var inside = new FakeNode("Inside").At(10, 10, 10, 10);
        var outside = new FakeNode("Outside").At(9000, 0, 10, 10);
        var shell = new FakeNode("Shell", BugseeViewNodeKind.Composite) { Handle = null }.Add(inside, outside);
        Assert.Equal(new[] { "Shell", "Inside" }, Run(h, shell));
    }
}
