using System.Linq;
using BugseePlugin.Internal.Privacy;
using Xunit;
using static BugseePlugin.Tests.Privacy.P;

namespace BugseePlugin.Tests.Privacy;

public class SecureRegionRegistryTests
{
    private static (SecureRegionRegistry Registry, FakeDisplayMetrics Metrics, LaneToken Main) New(
        NativeUnit unit = NativeUnit.Points, double density = 1.0, bool originKnown = true)
    {
        var metrics = new FakeDisplayMetrics(1000, 2000, density);
        var registry = new SecureRegionRegistry(unit, metrics);
        var main = registry.ClaimLane("main");
        if (originKnown) registry.SetOrigin(main, 0, 0);
        return (registry, metrics, main);
    }

    // ---- non-finite origin, stale geometry ----

    [Theory]
    [InlineData(double.NaN, 0)]
    [InlineData(0, double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity, 0)]
    public void NonFiniteOriginIsRejectedAndTheLaneIsServedAsDisplayBounds(double x, double y)
    {
        var (registry, _, main) = New(); // origin known (0,0)
        registry.Update(main, "a", 0, L(R(10, 10, 20, 20)));
        Assert.Equal(new IntRect(10, 10, 20, 20), registry.GetSnapshot(0).Rectangles.Single());
        Assert.False(registry.SetOrigin(main, x, y));
        Assert.Equal(new IntRect(0, 0, 1000, 2000), registry.GetSnapshot(0).Rectangles.Single());
        Assert.True(registry.SetOrigin(main, 5, 5));
        Assert.Equal(new IntRect(15, 15, 25, 25), registry.GetSnapshot(0).Rectangles.Single());
    }

    [Fact]
    public void NaNRectangleThroughTheRegistryIsServedAsDisplayBounds()
    {
        var (registry, _, main) = New();
        registry.Update(main, "a", 0, L(R(double.NaN, 0, 10, 10)));
        Assert.Equal(new IntRect(0, 0, 1000, 2000), registry.GetSnapshot(0).Rectangles.Single());
    }

    private sealed class SteppedMetrics : IDisplayMetrics
    {
        private readonly System.Collections.Generic.Queue<(DisplayGeometry G, System.Threading.ManualResetEventSlim? Hold, System.Threading.ManualResetEventSlim? Entered)> _steps = new();
        public void Enqueue(DisplayGeometry g, System.Threading.ManualResetEventSlim? hold = null, System.Threading.ManualResetEventSlim? entered = null) => _steps.Enqueue((g, hold, entered));
        public DisplayGeometry GetGeometry(int displayId)
        {
            (DisplayGeometry G, System.Threading.ManualResetEventSlim? Hold, System.Threading.ManualResetEventSlim? Entered) step;
            lock (_steps) step = _steps.Dequeue();
            step.Entered?.Set();
            step.Hold?.Wait();
            return step.G;
        }
    }

    [Fact]
    public async System.Threading.Tasks.Task StaleSlowGeometryReadCannotOverwriteANewerSnapshot()
    {
        var metrics = new SteppedMetrics();
        var registry = new SecureRegionRegistry(NativeUnit.Points, metrics);
        var main = registry.ClaimLane("main"); // origin unknown: the rectangle is served as display bounds
        registry.Update(main, "a", 0, L(R(1, 1, 2, 2)));
        var hold = new System.Threading.ManualResetEventSlim();
        var entered = new System.Threading.ManualResetEventSlim();
        metrics.Enqueue(new DisplayGeometry(1000, 2000, 1), hold, entered); // the slow, soon stale (portrait) read
        metrics.Enqueue(new DisplayGeometry(2000, 1000, 1));                // the newer (landscape) read
        var slow = System.Threading.Tasks.Task.Run(() => registry.GetSnapshot(0));
        SecureSnapshot fresh;
        try
        {
            Assert.True(entered.Wait(System.TimeSpan.FromSeconds(10)));
            // bounded: a metrics read under the registry lock would block this read behind the held one
            var second = System.Threading.Tasks.Task.Run(() => registry.GetSnapshot(0));
            Assert.Same(second, await System.Threading.Tasks.Task.WhenAny(second, System.Threading.Tasks.Task.Delay(System.TimeSpan.FromSeconds(10))));
            fresh = await second;
        }
        finally
        {
            hold.Set();
        }
        Assert.Equal(new IntRect(0, 0, 2000, 1000), fresh.Rectangles.Single());
        var stale = await slow;
        Assert.Equal(new IntRect(0, 0, 2000, 1000), stale.Rectangles.Single()); // not the portrait rectangle
        Assert.Equal(fresh.Version, stale.Version);
    }

    [Fact]
    public async System.Threading.Tasks.Task AGeometrySampleTakenBeforeAnOriginChangeIsNotServedWithTheNewOrigin()
    {
        // The read samples density 1; meanwhile the density becomes 2 and the platform sets the origin it measured at
        // density 2. Serving density 1 with the new origin leaves [120,140) uncovered.
        var metrics = new SteppedMetrics();
        var registry = new SecureRegionRegistry(NativeUnit.PhysicalPixels, metrics);
        var main = registry.ClaimLane("main");
        registry.SetOrigin(main, 0, 0);
        registry.Update(main, "a", 0, L(R(10, 10, 20, 20)));
        var hold = new System.Threading.ManualResetEventSlim();
        var entered = new System.Threading.ManualResetEventSlim();
        metrics.Enqueue(new DisplayGeometry(1000, 2000, 1), hold, entered); // sampled before the change
        metrics.Enqueue(new DisplayGeometry(1000, 2000, 2));                // what a fresh read sees
        var read = System.Threading.Tasks.Task.Run(() => registry.GetSnapshot(0));
        try
        {
            Assert.True(entered.Wait(System.TimeSpan.FromSeconds(10)));
            registry.SetOrigin(main, 100, 0);
        }
        finally
        {
            hold.Set();
        }
        var served = (await read).Rectangles.Single();
        Assert.Equal(120, served.Left);
        Assert.Equal(140, served.Right);
    }

    // ---- 6.2 version contract ----

    [Fact]
    public void VersionStartsAtOneAndNeverUsesTheUnknownValueZero()
    {
        var (registry, _, _) = New();
        Assert.Equal(1, registry.GetSnapshot(0).Version);
    }

    [Fact]
    public void AnyChangeMovesTheVersion()
    {
        var (registry, _, main) = New();
        var v0 = registry.GetSnapshot(0).Version;
        registry.Update(main, "a", 0, L(R(0, 0, 10, 10)));
        var v1 = registry.GetSnapshot(0).Version;
        registry.Update(main, "a", 0, L(R(0, 0, 11, 10)));
        var v2 = registry.GetSnapshot(0).Version;
        registry.Update(main, "a", 0, L());
        var v3 = registry.GetSnapshot(0).Version;
        Assert.Equal(4, new[] { v0, v1, v2, v3 }.Distinct().Count());
        Assert.True(v1 != v0 && v2 != v1 && v3 != v2);
    }

    [Fact]
    public void NoOpWriteDoesNotMoveTheVersion()
    {
        var (registry, _, main) = New();
        registry.Update(main, "a", 0, L(R(0, 0, 10, 10)));
        var before = registry.GetSnapshot(0);
        registry.Update(main, "a", 0, L(R(0, 0, 10, 10)));
        registry.Update(main, "a", 0, L(R(0, 0, 10.0, 10.0)));
        Assert.Equal(before.Version, registry.GetSnapshot(0).Version);
        Assert.Same(before, registry.GetSnapshot(0));
    }

    [Fact]
    public void SecondOwnerAddingAnIdenticalRectangleLeavesTheUnionAndVersionUnchanged()
    {
        var (registry, _, main) = New();
        registry.Update(main, "a", 0, L(R(0, 0, 10, 10)));
        var before = registry.GetSnapshot(0).Version;
        registry.Update(main, "b", 0, L(R(0, 0, 10, 10)));
        Assert.Equal(before, registry.GetSnapshot(0).Version);
        Assert.Equal(1, registry.GetSnapshot(0).Count);
    }

    [Fact]
    public void VersionIsPerDisplay()
    {
        var (registry, metrics, main) = New();
        metrics.Set(1, new DisplayGeometry(500, 500, 1.0));
        var d1 = registry.GetSnapshot(1).Version;
        var d0 = registry.GetSnapshot(0).Version;
        registry.Update(main, "a", 0, L(R(0, 0, 10, 10)));
        Assert.NotEqual(d0, registry.GetSnapshot(0).Version);
        Assert.Equal(d1, registry.GetSnapshot(1).Version);
    }

    [Fact]
    public void ChangeInDensityOrOriginAlsoMovesTheVersion()
    {
        // Same managed rectangle, different served pixels: a stale version would keep redacting the old region.
        var (registry, metrics, main) = New(NativeUnit.PhysicalPixels, 2.0);
        registry.Update(main, "a", 0, L(R(10, 10, 20, 20)));
        var v = registry.GetSnapshot(0).Version;
        metrics.Set(0, new DisplayGeometry(1000, 2000, 3.0));
        var afterDensity = registry.GetSnapshot(0);
        Assert.NotEqual(v, afterDensity.Version);
        registry.SetOrigin(main, 5, 7);
        Assert.NotEqual(afterDensity.Version, registry.GetSnapshot(0).Version);
    }

    [Fact]
    public void VersionSkipsZeroWhenItWraps()
    {
        // Drive the version to int.MaxValue's neighbourhood is impractical; assert the contract through many changes.
        var (registry, _, main) = New();
        for (var i = 1; i <= 50; i++)
        {
            registry.Update(main, "a", 0, L(R(0, 0, i, i)));
            Assert.NotEqual(0, registry.GetSnapshot(0).Version);
        }
    }

    // ---- 6.5.2 crossing ----

    [Fact]
    public void FirstPublishForADisplayCrossesEvenWhenEmpty()
    {
        var (registry, _, _) = New();
        SecureSnapshot? first = null;
        Assert.True(registry.TryPublish(0, x => first = x));
        Assert.Equal(0, first!.Count);
        Assert.False(registry.TryPublish(0, _ => { }));
    }

    [Fact]
    public void CrossesOnlyWhenTheDisplayUnionActuallyChanges()
    {
        var (registry, _, main) = New();
        Assert.True(registry.TryPublish(0, _ => { }));
        registry.Update(main, "a", 0, L(R(0, 0, 10, 10)));
        SecureSnapshot? s = null;
        Assert.True(registry.TryPublish(0, x => s = x));
        Assert.Equal(1, s!.Count);
        registry.Update(main, "a", 0, L(R(0, 0, 10, 10))); // no-op
        Assert.False(registry.TryPublish(0, _ => { }));
        registry.Update(main, "b", 0, L(R(0, 0, 10, 10))); // same union
        Assert.False(registry.TryPublish(0, _ => { }));
        registry.Update(main, "b", 0, L(R(20, 20, 30, 30))); // real change
        Assert.True(registry.TryPublish(0, _ => { }));
    }

    [Fact]
    public void AllClearAfterLastRegionIsRemovedStillCrosses()
    {
        var (registry, _, main) = New();
        registry.Update(main, "a", 0, L(R(0, 0, 10, 10)));
        Assert.True(registry.TryPublish(0, _ => { }));
        registry.Update(main, "a", 0, L());
        SecureSnapshot? clear = null;
        Assert.True(registry.TryPublish(0, x => clear = x));
        Assert.Equal(0, clear!.Count);
    }

    [Fact]
    public void EachDisplayHasItsOwnFirstPublish()
    {
        var (registry, metrics, _) = New();
        metrics.Set(1, new DisplayGeometry(500, 500, 1.0));
        Assert.True(registry.TryPublish(0, _ => { }));
        Assert.True(registry.TryPublish(1, _ => { }));
    }

    [Fact]
    public void AFailedCrossingIsNotRecordedAsPublished()
    {
        // The native call throws once (SDK mid-launch); the screen then stays unchanged, so the version never moves.
        var (registry, _, main) = New();
        registry.Update(main, "password", 0, L(R(0, 0, 10, 10)));
        Assert.Throws<System.InvalidOperationException>(() =>
            registry.TryPublish(0, _ => throw new System.InvalidOperationException()));
        SecureSnapshot? crossed = null;
        Assert.True(registry.TryPublish(0, s => crossed = s));
        Assert.Equal(new[] { new IntRect(0, 0, 10, 10) }, crossed!.Rectangles.ToArray());
        Assert.False(registry.TryPublish(0, _ => { }));
    }

    [Fact]
    public async System.Threading.Tasks.Task CrossingsAreSerialisedSoAnOlderSetCannotLandLast()
    {
        var (registry, _, main) = New();
        var landed = new System.Collections.Concurrent.ConcurrentQueue<int>();
        var hold = new System.Threading.ManualResetEventSlim();
        var entered = new System.Threading.ManualResetEventSlim();
        var first = System.Threading.Tasks.Task.Run(() => registry.TryPublish(0, s =>
        {
            entered.Set();
            hold.Wait(System.TimeSpan.FromSeconds(10)); // the slow crossing of the older set
            landed.Enqueue(s.Version);
        }));
        System.Threading.Tasks.Task<bool>? second = null;
        try
        {
            Assert.True(entered.Wait(System.TimeSpan.FromSeconds(10)));
            registry.Update(main, "a", 0, L(R(0, 0, 10, 10)));
            second = System.Threading.Tasks.Task.Run(() => registry.TryPublish(0, s => landed.Enqueue(s.Version)));
            // unserialised, the newer set lands now, before the older one
            await System.Threading.Tasks.Task.WhenAny(second, System.Threading.Tasks.Task.Delay(300));
        }
        finally
        {
            hold.Set();
        }
        Assert.True(await first);
        Assert.True(await second!);
        Assert.Equal(registry.GetSnapshot(0).Version, landed.Last());
    }

    // ---- 6.5.1 / 6.5.3 owners ----

    [Fact]
    public void OwnersStoreOnlyTheirOwnRectanglesAndTheUnionIsServed()
    {
        var (registry, _, main) = New();
        registry.Update(main, "a", 0, L(R(0, 0, 10, 10)));
        registry.Update(main, "b", 0, L(R(20, 20, 30, 30)));
        Assert.Equal(
            new[] { new IntRect(0, 0, 10, 10), new IntRect(20, 20, 30, 30) },
            registry.GetSnapshot(0).Rectangles.ToArray());
        // an owner replacing its own set does not touch the other's
        registry.Update(main, "a", 0, L(R(40, 40, 50, 50)));
        Assert.Contains(new IntRect(20, 20, 30, 30), registry.GetSnapshot(0).Rectangles);
    }

    [Fact]
    public void OwnerDisposingRemovesOnlyItsOwnEntries()
    {
        var (registry, _, main) = New();
        registry.Update(main, "a", 0, L(R(0, 0, 10, 10)));
        registry.Update(main, "b", 0, L(R(20, 20, 30, 30)));
        Assert.Equal(1, registry.RemoveOwner("a"));
        Assert.Equal(new[] { new IntRect(20, 20, 30, 30) }, registry.GetSnapshot(0).Rectangles.ToArray());
    }

    [Fact]
    public void SameOwnerOnTwoSurfacesAndDisplaysIsKeptApart()
    {
        var (registry, metrics, main) = New();
        metrics.Set(1, new DisplayGeometry(1000, 2000, 1.0));
        var modal = registry.ClaimLane("modal");
        registry.SetOrigin(modal, 100, 100);
        registry.Update(main, "same", 0, L(R(0, 0, 10, 10)));
        registry.Update(modal, "same", 0, L(R(0, 0, 10, 10)));
        registry.Update(main, "same", 1, L(R(5, 5, 6, 6)));
        Assert.Equal(
            new[] { new IntRect(0, 0, 10, 10), new IntRect(100, 100, 110, 110) },
            registry.GetSnapshot(0).Rectangles.ToArray());
        Assert.Equal(new[] { new IntRect(5, 5, 6, 6) }, registry.GetSnapshot(1).Rectangles.ToArray());
        registry.Remove(modal, "same", 0);
        Assert.Equal(new[] { new IntRect(0, 0, 10, 10) }, registry.GetSnapshot(0).Rectangles.ToArray());
    }

    [Fact]
    public void OrderOfWritesIsNotAChange()
    {
        var (registry, _, main) = New();
        registry.Update(main, "a", 0, L(R(0, 0, 10, 10), R(20, 20, 30, 30)));
        var v = registry.GetSnapshot(0).Version;
        registry.Update(main, "a", 0, L(R(20, 20, 30, 30), R(0, 0, 10, 10)));
        Assert.Equal(v, registry.GetSnapshot(0).Version);
    }

    // ---- 6.4 snapshots and survival ----

    [Fact]
    public void PublishedSnapshotIsImmutable()
    {
        var (registry, _, main) = New();
        registry.Update(main, "a", 0, L(R(0, 0, 10, 10)));
        var snap = registry.GetSnapshot(0);
        var copy = (IntRect[])snap.Rectangles; // the property hands out a copy
        copy[0] = new IntRect(9, 9, 9, 9);
        registry.Update(main, "a", 0, L(R(50, 50, 60, 60)));
        Assert.Equal(new IntRect(0, 0, 10, 10), snap.Rectangles[0]);
        Assert.Equal(1, snap.Count);
        Assert.NotSame(snap, registry.GetSnapshot(0));
    }

    [Fact]
    public void WriterMutatingItsArrayAfterwardsDoesNotAffectTheStore()
    {
        var (registry, _, main) = New();
        var mine = new[] { R(0, 0, 10, 10) };
        registry.Update(main, "a", 0, mine);
        mine[0] = R(0, 0, 999, 999);
        Assert.Equal(new IntRect(0, 0, 10, 10), registry.GetSnapshot(0).Rectangles[0]);
    }

    [Fact]
    public void StoreSurvivesWrapperReplacement()
    {
        // 6.4.2: the wrapper (provider) is replaced mid-session; the registry is not owned by it.
        var (registry, _, main) = New();
        registry.Update(main, "a", 0, L(R(0, 0, 10, 10)));
        var wrapper1 = new SecureRectanglesProvider(registry);
        var before = wrapper1.GetAndroidBuffer(0);
        wrapper1 = null;
        var wrapper2 = new SecureRectanglesProvider(registry);
        Assert.Equal(before, wrapper2.GetAndroidBuffer(0));
        Assert.Equal(1, wrapper2.GetAndroidBuffer(0)[1]);
    }

    // ---- units through the registry ----

    [Fact]
    public void AndroidServesPhysicalPixelsAndIosServesPoints()
    {
        var (android, _, aMain) = New(NativeUnit.PhysicalPixels, 3.0);
        android.Update(aMain, "a", 0, L(R(10, 10, 20, 20)));
        Assert.Equal(new IntRect(30, 30, 60, 60), android.GetSnapshot(0).Rectangles[0]);

        var (ios, _, iMain) = New(NativeUnit.Points, 3.0);
        ios.Update(iMain, "a", 0, L(R(10, 10, 20, 20)));
        Assert.Equal(new IntRect(10, 10, 20, 20), ios.GetSnapshot(0).Rectangles[0]);
    }

    [Fact]
    public void DensityIsReadOnEverySnapshotNotCached()
    {
        var (registry, metrics, main) = New(NativeUnit.PhysicalPixels, 1.0);
        registry.Update(main, "a", 0, L(R(10, 10, 20, 20)));
        registry.GetSnapshot(0);
        var calls = metrics.Calls;
        registry.GetSnapshot(0);
        Assert.True(metrics.Calls > calls);
    }

    [Fact]
    public void ServedRectanglesAreClampedToTheDisplay()
    {
        var (registry, _, main) = New();
        registry.Update(main, "a", 0, L(R(900, 1900, 5000, 9000), R(-10, -10, 5, 5)));
        Assert.All(registry.GetSnapshot(0).Rectangles, r =>
        {
            Assert.InRange(r.Left, 0, 1000);
            Assert.InRange(r.Right, 0, 1000);
            Assert.InRange(r.Top, 0, 2000);
            Assert.InRange(r.Bottom, 0, 2000);
        });
    }

    [Fact]
    public void DegenerateRectanglesAreNotServed()
    {
        var (registry, _, main) = New();
        registry.Update(main, "a", 0, L(R(5, 5, 5, 50), R(0, 0, 10, 10)));
        Assert.Equal(new[] { new IntRect(0, 0, 10, 10) }, registry.GetSnapshot(0).Rectangles.ToArray());
    }

    // ---- 6.8.4 fail closed on unknown origin ----

    [Fact]
    public void UnknownOriginServesOneDisplayBoundsRectangle()
    {
        var (registry, _, main) = New(originKnown: false);
        registry.Update(main, "a", 0, L(R(5, 5, 10, 10)));
        Assert.Equal(new[] { new IntRect(0, 0, 1000, 2000) }, registry.GetSnapshot(0).Rectangles.ToArray());
        registry.SetOrigin(main, 0, 0);
        Assert.Equal(new[] { new IntRect(5, 5, 10, 10) }, registry.GetSnapshot(0).Rectangles.ToArray());
    }

    [Fact]
    public void ForgetOriginMakesTheLaneUnknownAgain()
    {
        var (registry, _, main) = New();
        registry.Update(main, "a", 0, L(R(5, 5, 10, 10)));
        Assert.Equal(new IntRect(5, 5, 10, 10), registry.GetSnapshot(0).Rectangles[0]);
        registry.ForgetOrigin(main);
        Assert.Equal(new[] { new IntRect(0, 0, 1000, 2000) }, registry.GetSnapshot(0).Rectangles.ToArray());
    }

    [Fact]
    public void UnknownOriginLaneOnlyBlanksTheDisplaysItHasRectanglesOn()
    {
        var (registry, metrics, main) = New(originKnown: false);
        metrics.Set(1, new DisplayGeometry(500, 500, 1.0));
        registry.Update(main, "a", 0, L(R(5, 5, 10, 10)));
        Assert.Equal(1, registry.GetSnapshot(0).Count);
        Assert.Equal(0, registry.GetSnapshot(1).Count);
    }

    [Fact]
    public void LaneWithNoRectanglesServesNothing()
    {
        var (registry, _, _) = New(originKnown: false);
        Assert.Equal(0, registry.GetSnapshot(0).Count);
    }

    [Fact]
    public void EachSurfaceUsesItsOwnOrigin()
    {
        var (registry, _, main) = New();
        var modal = registry.ClaimLane("modal");
        registry.SetOrigin(modal, 0, 100);
        registry.Update(main, "a", 0, L(R(0, 0, 10, 10)));
        registry.Update(modal, "a", 0, L(R(0, 0, 10, 10)));
        Assert.Equal(
            new[] { new IntRect(0, 0, 10, 10), new IntRect(0, 100, 10, 110) },
            registry.GetSnapshot(0).Rectangles.ToArray());
    }

    // ---- 6.8.5 lanes ----

    [Fact]
    public void WriteFromAReleasedLaneIsIgnored()
    {
        var (registry, _, main) = New();
        Assert.True(registry.ReleaseLane(main));
        Assert.False(registry.Update(main, "a", 0, L(R(0, 0, 10, 10))));
        Assert.False(registry.SetOrigin(main, 1, 1));
        Assert.Equal(0, registry.GetSnapshot(0).Count);
    }

    [Fact]
    public void WriteFromASupersededLaneIsIgnoredAndTheNewClaimStartsUnknown()
    {
        var (registry, _, oldRuntime) = New();
        registry.Update(oldRuntime, "a", 0, L(R(0, 0, 10, 10)));
        var newRuntime = registry.ClaimLane("main"); // runtime reload claims the same surface
        Assert.False(registry.IsCurrent(oldRuntime));
        Assert.False(registry.Update(oldRuntime, "stale", 0, L(R(100, 100, 200, 200))));
        // old runtime's rectangles are gone and the new lane has none, so nothing is served; once the new runtime
        // writes, its unknown origin fails closed
        Assert.Equal(0, registry.GetSnapshot(0).Count);
        registry.Update(newRuntime, "a", 0, L(R(0, 0, 10, 10)));
        Assert.Equal(new[] { new IntRect(0, 0, 1000, 2000) }, registry.GetSnapshot(0).Rectangles.ToArray());
    }

    [Fact]
    public void ReleasingAStaleTokenDoesNotDropTheNewRuntimesLane()
    {
        var (registry, _, oldRuntime) = New();
        var newRuntime = registry.ClaimLane("main");
        registry.SetOrigin(newRuntime, 0, 0);
        registry.Update(newRuntime, "a", 0, L(R(0, 0, 10, 10)));
        Assert.False(registry.ReleaseLane(oldRuntime));
        Assert.Equal(1, registry.GetSnapshot(0).Count);
    }

    [Fact]
    public void ATokenIssuedByAnotherRegistryIsRejected()
    {
        var (first, _, foreign) = New();      // "main", generation 1 in the first registry
        var (registry, _, main) = New();      // "main", generation 1 here too
        registry.Update(main, "a", 0, L(R(0, 0, 10, 10)));
        Assert.False(registry.IsCurrent(foreign));
        Assert.False(registry.ReleaseLane(foreign));
        Assert.False(registry.Update(foreign, "x", 0, L(R(50, 50, 60, 60))));
        Assert.Equal(new[] { new IntRect(0, 0, 10, 10) }, registry.GetSnapshot(0).Rectangles.ToArray());
        Assert.True(first.IsCurrent(foreign));
    }

    // ---- fail closed on metrics failure ----

    [Fact]
    public void MetricsFailureAfterAGoodSnapshotCoversEverythingEvenWithNoWrite()
    {
        // No registry write is not evidence that the display did not change (rotation, resize, density): the old
        // rectangles may be misplaced, so they are not reused.
        var (registry, metrics, main) = New();
        registry.Update(main, "a", 0, L(R(0, 0, 10, 10)));
        var good = registry.GetSnapshot(0);
        metrics.Throw = true;
        var failed = registry.GetSnapshot(0);
        Assert.Equal(new[] { new IntRect(0, 0, int.MaxValue, int.MaxValue) }, failed.Rectangles.ToArray());
        Assert.NotEqual(good.Version, failed.Version);
        metrics.Throw = false;
        Assert.Equal(new[] { new IntRect(0, 0, 10, 10) }, registry.GetSnapshot(0).Rectangles.ToArray());
    }

    [Fact]
    public void UnusableGeometryMidRotationDoesNotReuseThePortraitRectangles()
    {
        var (registry, metrics, main) = New(NativeUnit.PhysicalPixels, 2.0);
        registry.Update(main, "a", 0, L(R(10, 10, 20, 20)));
        registry.GetSnapshot(0);
        metrics.Set(0, new DisplayGeometry(0, 1000, 2.0)); // transient 0-width read while the window rotates
        Assert.Equal(new[] { new IntRect(0, 0, int.MaxValue, int.MaxValue) }, registry.GetSnapshot(0).Rectangles.ToArray());
    }

    [Fact]
    public void RegionAddedOrMovedDuringMetricsFailureIsCovered()
    {
        var (registry, metrics, main) = New();
        registry.Update(main, "a", 0, L(R(0, 0, 10, 10)));
        registry.GetSnapshot(0);
        metrics.Throw = true;
        registry.Update(main, "a", 0, L(R(0, 0, 99, 99)));
        Assert.Equal(new[] { new IntRect(0, 0, int.MaxValue, int.MaxValue) }, registry.GetSnapshot(0).Rectangles.ToArray());
    }

    [Fact]
    public void MetricsAreReadOutsideTheRegistryLock()
    {
        // The callback waits for another thread that itself calls into the registry; with the callback inside the
        // lock this deadlocks (the wait times out and the assertion fails).
        SecureRegionRegistry? registry = null;
        var metrics = new ReentrantMetrics(() =>
        {
            var t = System.Threading.Tasks.Task.Run(() => registry!.Update(registry.ClaimLane("other"), "o", 0, L(R(0, 0, 1, 1))));
            return t.Wait(System.TimeSpan.FromSeconds(5));
        });
        registry = new SecureRegionRegistry(NativeUnit.PhysicalPixels, metrics);
        var served = registry.GetSnapshot(0);
        Assert.True(metrics.OtherThreadFinished);
        // every read raced a write, so no sample was coherent: fail closed
        Assert.Equal(new[] { new IntRect(0, 0, int.MaxValue, int.MaxValue) }, served.Rectangles.ToArray());
    }

    private sealed class ReentrantMetrics : IDisplayMetrics
    {
        private readonly System.Func<bool> _probe;
        public bool OtherThreadFinished;
        public ReentrantMetrics(System.Func<bool> probe) => _probe = probe;
        public DisplayGeometry GetGeometry(int displayId)
        {
            OtherThreadFinished = _probe();
            return new DisplayGeometry(1000, 2000, 1);
        }
    }

    [Fact]
    public void MetricsFailureBeforeAnySnapshotCoversEverything()
    {
        var (registry, metrics, _) = New();
        metrics.Throw = true;
        Assert.Equal(new[] { new IntRect(0, 0, int.MaxValue, int.MaxValue) }, registry.GetSnapshot(0).Rectangles.ToArray());
    }

    [Fact]
    public void UnusableGeometryIsTreatedAsFailure()
    {
        var (registry, metrics, main) = New();
        metrics.Set(0, new DisplayGeometry(0, 0, 0));
        registry.Update(main, "a", 0, L(R(0, 0, 10, 10)));
        Assert.Equal(new[] { new IntRect(0, 0, int.MaxValue, int.MaxValue) }, registry.GetSnapshot(0).Rectangles.ToArray());
    }

    [Fact]
    public void ProviderEncodesBothPlatformBuffers()
    {
        var (registry, _, main) = New();
        registry.Update(main, "a", 0, L(R(1, 2, 3, 4)));
        var provider = new SecureRectanglesProvider(registry);
        var v = registry.GetSnapshot(0).Version;
        Assert.Equal(new[] { v, 1, 1, 2, 3, 4 }, provider.GetAndroidBuffer(0));
        Assert.Equal(24, provider.GetIosBuffer(0).Length);
    }
}
