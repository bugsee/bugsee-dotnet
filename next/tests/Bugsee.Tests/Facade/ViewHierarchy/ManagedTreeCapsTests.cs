using System;
using System.Linq;
using System.Text;
using System.Text.Json;
using BugseePlugin.Internal.Facade.ViewHierarchy;
using Xunit;
using static BugseePlugin.Tests.Facade.ViewHierarchy.WalkHarness;

namespace BugseePlugin.Tests.Facade.ViewHierarchy;

/// <summary>Design 6.1 and 8.1: every limit stops the walk and marks it the same way; the walk is iterative and cycle-safe.</summary>
public class ManagedTreeCapsTests
{
    private static bool Truncated(JsonElement n) => n.TryGetProperty("truncated", out var t) && t.GetBoolean();

    private static bool RootTruncated(JsonElement root) => Opt(root, "truncated") == "True";

    private static int Depth(JsonElement n) => 1 + Subitems(n).Select(Depth).DefaultIfEmpty(0).Max();

    /// <summary>window -> 10 pages -> 10 views each.</summary>
    private static FakeNode Grid()
    {
        var w = WalkHarness.Window();
        for (var i = 0; i < 10; i++)
        {
            var p = new FakeNode("P" + i, BugseeViewNodeKind.Page);
            for (var j = 0; j < 10; j++) p.Add(new FakeNode("V" + i + "_" + j));
            w.Add(p);
        }
        return w;
    }

    private static FakeNode Chain(int length)
    {
        var w = WalkHarness.Window();
        var tip = w;
        for (var i = 0; i < length; i++)
        {
            var n = new FakeNode("C" + i);
            tip.Add(n);
            tip = n;
        }
        return w;
    }

    [Fact]
    public void AWalkThatHitsNoLimitCarriesNoTruncationMarker()
    {
        var h = new WalkHarness();
        var root = Parse(h.Run(Grid()));
        Assert.False(RootTruncated(root));
        Assert.DoesNotContain(All(root), Truncated);
    }

    public static TheoryData<string> Causes => new() { "time", "emitted", "visited", "depth" };

    private static ViewTreeLimits LimitsFor(string cause) => cause switch
    {
        "time" => new ViewTreeLimits { TimeBudgetMs = 3 },
        "emitted" => new ViewTreeLimits { MaxEmitted = 6 },
        "visited" => new ViewTreeLimits { MaxVisited = 8 },
        _ => new ViewTreeLimits { MaxDepth = 2 },
    };

    [Theory]
    [MemberData(nameof(Causes))]
    public void EveryLimitMarksTheWalkTheSameWay(string cause)
    {
        var h = new WalkHarness { Limits = LimitsFor(cause) };
        h.Clock.StepMs = 1;
        var root = Parse(h.Run(Grid()));
        Assert.True(RootTruncated(root), cause);
        var window = Subitems(root).Single();
        Assert.True(Truncated(window), cause);

        // the marked nodes form an upward-closed set: a marked node's parent is marked too
        void Check(JsonElement n, bool parentMarked)
        {
            if (Truncated(n)) Assert.True(parentMarked, cause);
            foreach (var k in Subitems(n)) Check(k, Truncated(n));
        }
        foreach (var k in Subitems(window)) Check(k, true);
        Assert.Equal(1, h.Probe.Calls);
    }

    [Fact]
    public void TheEmittedNodeCapCutsInPreOrderAndMarksTheOpenAncestors()
    {
        var h = new WalkHarness { Limits = new ViewTreeLimits { MaxEmitted = 5 } };
        var root = Parse(h.Run(Grid()));
        var all = All(root).Skip(1).ToList(); // without the application root
        Assert.Equal(5, all.Count);
        Assert.Equal(new[] { "MyApp.MainWindow", "P0", "V0_0", "V0_1", "V0_2" }, all.Select(n => n.GetProperty("class_name").GetString()).ToArray());
        Assert.True(Truncated(all[0]));
        Assert.True(Truncated(all[1]));
        Assert.False(Truncated(all[2]));
    }

    [Fact]
    public void TheVisitCapTripsBeforeTheEmitCapOnAWideFanOutOfHiddenNodes()
    {
        var h = new WalkHarness { Limits = new ViewTreeLimits { MaxVisited = 50, MaxEmitted = 2000 } };
        var w = WalkHarness.Window(new FakeNode("Shown"));
        for (var i = 0; i < 500; i++) w.Add(new FakeNode("H" + i) { Visible = false });
        var root = Parse(h.Run(w));
        Assert.True(RootTruncated(root));
        Assert.True(Truncated(Subitems(root).Single()));
    }

    [Fact]
    public void ADefaultWalkOverTwentyThousandHiddenSiblingsStopsAtTheVisitCap()
    {
        var h = new WalkHarness();
        var w = WalkHarness.Window(new FakeNode("Shown"));
        var hidden = Enumerable.Range(0, 20_000).Select(i => new FakeNode("H" + i) { Visible = false }).ToArray();
        w.Add(hidden);
        var root = Parse(h.Run(w));
        Assert.True(RootTruncated(root));
        Assert.True(hidden.Count(n => n.Reads("IsVisible") > 0) <= 16_000);
    }

    [Fact]
    public void AFiftyThousandDeepChainIsCutAtTheDepthCapWithoutAStackOverflow()
    {
        var h = new WalkHarness();
        var root = Parse(h.Run(Chain(50_000)));
        Assert.Equal(201, Depth(root)); // root 0, window 1, nodes down to depth 200
        Assert.True(RootTruncated(root));
        var deepest = All(root).Last();
        Assert.True(Truncated(deepest));
        Assert.All(All(root).Skip(1).Where(n => Subitems(n).Any()), n => Assert.True(Truncated(n)));
    }

    private static int DeepestStackFor(int length)
    {
        var chain = Chain(length);
        var all = new System.Collections.Generic.List<FakeNode>();
        for (var n = chain; ; n = n.Kids[0])
        {
            n.RecordFrames = true;
            all.Add(n);
            if (n.Kids.Count == 0) break;
        }
        Assert.NotNull(new WalkHarness().Run(chain));
        return all.Max(n => n.MaxFrames);
    }

    [Fact]
    public void TheAssemblePhaseUsesAnExplicitStackNotOneFramePerTreeLevel()
    {
        // The default cap of 200 levels must not cost 200 frames: a stack overflow cannot be caught (iOS main thread: 1 MB).
        var shallow = DeepestStackFor(3);
        var deep = DeepestStackFor(190);
        Assert.True(deep - shallow < 20, "stack growth from 3 to 190 levels: " + (deep - shallow) + " frames");
    }

    [Fact]
    public void ADepthCapOverrideIsHonoured()
    {
        var h = new WalkHarness { Limits = new ViewTreeLimits { MaxDepth = 5 } };
        var root = Parse(h.Run(Chain(40)));
        Assert.Equal(6, Depth(root));
    }

    [Fact]
    public void ACycleTerminatesAndEveryNodeIsReportedOnce()
    {
        var h = new WalkHarness();
        var a = new FakeNode("A");
        var b = new FakeNode("B");
        a.Add(b);
        b.ChildrenOverride = () => new IBugseeViewNode[] { a, new FakeNode("Leaf") };
        var root = Parse(h.Run(WalkHarness.Window(a)));
        Assert.Equal(new[] { "A", "B", "Leaf" }, All(root).Skip(2).Select(n => n.GetProperty("class_name").GetString()).ToArray());
    }

    [Fact]
    public void ACycleThatEmitsNothingStillTerminates()
    {
        var h = new WalkHarness();
        var a = new FakeNode("A", BugseeViewNodeKind.Composite) { Handle = null };
        var b = new FakeNode("B", BugseeViewNodeKind.Composite) { Handle = null };
        a.Add(b);
        b.Add(a);
        Assert.Null(h.Run(a));
    }

    [Fact]
    public void ANodeReachableTwiceIsReportedOnce()
    {
        var h = new WalkHarness();
        var shared = new FakeNode("Shared");
        var root = Parse(h.Run(WalkHarness.Window(new FakeNode("P1").Add(shared), new FakeNode("P2").Add(shared))));
        Assert.Single(All(root), n => n.GetProperty("class_name").GetString() == "Shared");
    }

    [Fact]
    public void ATinyBudgetStillAnswersWithTheRootTheWindowsAndTheMarkers()
    {
        var h = new WalkHarness { Limits = new ViewTreeLimits { TimeBudgetMs = 0 } };
        h.Clock.StepMs = 1;
        var root = Parse(h.Run(Grid()));
        Assert.True(RootTruncated(root));
        var window = Subitems(root).Single();
        Assert.True(Truncated(window));
    }

    [Fact]
    public void AnOversizedPayloadIsReplacedByTheRootAndTheWindowsOnly()
    {
        var h = new WalkHarness { Limits = new ViewTreeLimits { MaxBytes = 400 } };
        var json = h.Run(Grid())!;
        Assert.True(Encoding.UTF8.GetByteCount(json) <= 400);
        var root = Parse(json);
        Assert.True(RootTruncated(root));
        var window = Subitems(root).Single();
        Assert.True(Truncated(window));
        Assert.Empty(Subitems(window));
        Assert.Equal("[0,0,1080,2400]", window.GetProperty("bounds").GetRawText());
    }

    [Fact]
    public void APayloadThatCannotFitEvenAsTheRootAnswersNull()
    {
        var h = new WalkHarness { Limits = new ViewTreeLimits { MaxBytes = 10 } };
        Assert.Null(h.Run(Grid()));
    }

    [Fact]
    public void ATimeLimitHitWhileCollectingStopsTheCollectionBeforeTheProbe()
    {
        var h = new WalkHarness { Limits = new ViewTreeLimits { TimeBudgetMs = 6 } };
        h.Clock.StepMs = 1;
        Parse(h.Run(Grid()));
        Assert.True(h.Probe.HandlesSeen < 20, "collection went on after the budget was spent: " + h.Probe.HandlesSeen);
    }

    [Fact]
    public void ATimeLimitHitDuringTheProbeStopsTheAssemblyAtOnce()
    {
        var h = new WalkHarness { Limits = new ViewTreeLimits { TimeBudgetMs = 10 } };
        h.Probe.Override = handles =>
        {
            h.Clock.StepMs = 1000; // the native crossing was slow: the next clock read is far past the budget
            _ = h.Clock.NowMs;
            return handles.Select(x => new ProbeResult(true, true, true, 0, 0, 100, 100, 1f, false, false, false, null)).ToArray();
        };
        var root = Parse(h.Run(Grid()));
        Assert.True(RootTruncated(root));
        var window = Subitems(root).Single();
        Assert.True(Truncated(window));
        Assert.Empty(Subitems(window));
    }

    [Fact]
    public void OnceTheEmitCapTripsNothingMoreIsEmittedEvenWhenACompositeGivesItsSlotBack()
    {
        var h = new WalkHarness { Limits = new ViewTreeLimits { MaxEmitted = 3 } };
        var shell = new FakeNode("Shell", BugseeViewNodeKind.Composite) { Handle = null }.Add(new FakeNode("Y"));
        var w = WalkHarness.Window(new FakeNode("X"), shell, new FakeNode("Z"));
        var names = All(Parse(h.Run(w))).Skip(1).Select(n => n.GetProperty("class_name").GetString()).ToArray();
        Assert.Equal(new[] { "MyApp.MainWindow", "X" }, names);
    }

    [Fact]
    public void ACompositeThatEndsUpEmptyGivesItsSlotBack()
    {
        var h = new WalkHarness { Limits = new ViewTreeLimits { MaxEmitted = 3 } };
        var shell = new FakeNode("Shell", BugseeViewNodeKind.Composite) { Handle = null }.Add(new FakeNode("Hidden") { Visible = false });
        var root = Parse(h.Run(WalkHarness.Window(shell, new FakeNode("A"), new FakeNode("B"))));
        Assert.Equal(new[] { "MyApp.MainWindow", "A", "B" }, All(root).Skip(1).Select(n => n.GetProperty("class_name").GetString()).ToArray());
        Assert.False(RootTruncated(root));
    }

    [Fact]
    public void WindowsAreNeverCutByTheEmitCapOnlyWhatIsBelowThem()
    {
        var h = new WalkHarness { Limits = new ViewTreeLimits { MaxEmitted = 1 } };
        var w1 = new FakeNode("W1", BugseeViewNodeKind.Window).At(0, 0, 100, 100).Add(new FakeNode("A"));
        var w2 = new FakeNode("W2", BugseeViewNodeKind.Window).At(0, 0, 100, 100).Add(new FakeNode("B"));
        var root = Parse(h.Run(w1, w2));
        var windows = Subitems(root).ToList();
        Assert.Equal(new[] { "W1", "W2" }, windows.Select(n => n.GetProperty("class_name").GetString()).ToArray());
        Assert.All(windows, n => Assert.Empty(Subitems(n)));
        Assert.All(windows, n => Assert.True(Truncated(n)));
    }

    [Fact]
    public void TheDefaultLimitsAreTheDesignedOnes()
    {
        var d = ViewTreeLimits.Default;
        Assert.Equal(40, d.TimeBudgetMs);
        Assert.Equal(2000, d.MaxEmitted);
        Assert.Equal(16_000, d.MaxVisited);
        Assert.Equal(200, d.MaxDepth);
        Assert.Equal(512 * 1024, d.MaxBytes);
    }
}
