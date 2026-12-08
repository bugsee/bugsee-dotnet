using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using BugseePlugin.Internal.Adapters.Ios;
using BugseePlugin.Internal.Privacy;
using Xunit;

namespace BugseePlugin.Tests.Adapters.Ios;

public class IosSecureRectanglesTests
{
    private static int[] Ints(byte[] bytes)
    {
        var r = new int[bytes.Length / 4];
        for (var i = 0; i < r.Length; i++) r[i] = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(i * 4, 4));
        return r;
    }

    private static (IosAdapterCore Core, FakeMain Main, FakeScreen Screen, LaneToken Lane) Make(double scale = 3)
    {
        var main = new FakeMain();
        var screen = new FakeScreen { Geometry = new DisplayGeometry(390, 844, scale) };
        var core = IosT.Core(main: main, screen: screen);
        core.Start();
        var lane = core.SecureRegions.ClaimLane("root");
        core.SecureRegions.SetOrigin(lane, 0, 0);
        return (core, main, screen, lane);
    }

    [Fact]
    public void RectanglesAreInPointsNotMultipliedByTheScreenScale()
    {
        var (core, _, _, lane) = Make(scale: 3);
        core.SecureRegions.Update(lane, "a", 0, new[] { new SecureRect(10, 20, 110, 70) });
        var answer = core.Callbacks.OnSecureRectangles(0);
        Assert.Equal(SecureRectanglesAnswerKind.Data, answer.Kind);
        var ints = Ints(answer.Bytes!);
        Assert.Equal(1, ints[1]);
        Assert.Equal(new[] { 10, 20, 110, 70 }, ints[2..6]);
    }

    [Fact]
    public void FractionalEdgesRoundOutwardAndClampToTheScreenInPoints()
    {
        var (core, _, _, lane) = Make();
        core.SecureRegions.Update(lane, "a", 0, new[] { new SecureRect(10.2, 20.7, 100.1, 843.9), new SecureRect(380, 0, 500, 10) });
        var ints = Ints(core.Callbacks.OnSecureRectangles(0).Bytes!);
        Assert.Equal(2, ints[1]);
        // sorted: (10,20,101,844) then (380,0,390,10)
        Assert.Equal(new[] { 10, 20, 101, 844 }, ints[2..6]);
        Assert.Equal(new[] { 380, 0, 390, 10 }, ints[6..10]);
    }

    [Fact]
    public void VersionChangesWithTheSetAndStaysWhileItIsUnchanged()
    {
        var (core, _, _, lane) = Make();
        core.SecureRegions.Update(lane, "a", 0, new[] { new SecureRect(0, 0, 10, 10) });
        var v1 = Ints(core.Callbacks.OnSecureRectangles(0).Bytes!)[0];
        var v1again = Ints(core.Callbacks.OnSecureRectangles(0).Bytes!)[0];
        core.SecureRegions.Update(lane, "a", 0, new[] { new SecureRect(0, 0, 11, 10) });
        var v2 = Ints(core.Callbacks.OnSecureRectangles(0).Bytes!)[0];
        Assert.Equal(v1, v1again);
        Assert.NotEqual(v1, v2);
        Assert.NotEqual(0, v1); // 0 is "unknown": never answered
    }

    [Fact]
    public void AnEmptySetIsABufferWithCountZeroNeverNil()
    {
        var (core, _, _, _) = Make();
        var answer = core.Callbacks.OnSecureRectangles(0);
        Assert.Equal(SecureRectanglesAnswerKind.Data, answer.Kind);
        var ints = Ints(answer.Bytes!);
        Assert.Equal(0, ints[1]);
    }

    [Fact]
    public void EveryCallReturnsAFreshArray()
    {
        var (core, _, _, lane) = Make();
        core.SecureRegions.Update(lane, "a", 0, new[] { new SecureRect(0, 0, 10, 10) });
        var a = core.Callbacks.OnSecureRectangles(0).Bytes!;
        var b = core.Callbacks.OnSecureRectangles(0).Bytes!;
        Assert.NotSame(a, b);
        Assert.Equal(a, b);
    }

    [Fact]
    public void ALaneWithoutAnOriginCoversTheWholeScreenInPoints()
    {
        var (core, _, _, _) = Make();
        var lane2 = core.SecureRegions.ClaimLane("other");
        core.SecureRegions.Update(lane2, "x", 0, new[] { new SecureRect(0, 0, 5, 5) });
        var ints = Ints(core.Callbacks.OnSecureRectangles(0).Bytes!);
        Assert.Equal(new[] { 0, 0, 390, 844 }, ints[2..6]);
    }

    [Fact]
    public void WhenTheBufferSourceFailsTheAnswerIsTheKeepPreviousSignalNotNil()
    {
        var bridge = new IosSecureRectanglesBridge(_ => throw new InvalidOperationException("boom"));
        var answer = bridge.Get(0);
        Assert.Equal(SecureRectanglesAnswerKind.KeepPrevious, answer.Kind);
        Assert.Null(answer.Bytes);
        Assert.Equal(1, bridge.FailureCount);
    }

    [Fact]
    public void AFailedBufferCallIsAnsweredAgainByTheNextCall()
    {
        var calls = 0;
        var bridge = new IosSecureRectanglesBridge(_ => ++calls == 1 ? throw new InvalidOperationException("boom") : new byte[] { 1 });
        Assert.Equal(SecureRectanglesAnswerKind.KeepPrevious, bridge.Get(0).Kind);
        Assert.Equal(new byte[] { 1 }, bridge.Get(0).Bytes);
        Assert.Equal(2, calls);
    }

    [Fact]
    public void EveryPullAnswersTheCurrentSetSoAnOlderSetNeverOutlivesANewerOne()
    {
        var (core, _, _, lane) = Make();
        core.SecureRegions.Update(lane, "a", 0, new[] { new SecureRect(1, 1, 5, 5) });
        var first = Ints(core.Callbacks.OnSecureRectangles(0).Bytes!);
        core.SecureRegions.Update(lane, "a", 0, new[] { new SecureRect(2, 2, 9, 9) });
        var second = Ints(core.Callbacks.OnSecureRectangles(0).Bytes!);
        var again = Ints(core.Callbacks.OnSecureRectangles(0).Bytes!); // unchanged set still answers (pull API)
        Assert.True(second[0] > first[0]);
        Assert.Equal(second, again);
    }

    [Fact]
    public void ARegistryInPhysicalPixelsIsRefused()
    {
        var registry = new SecureRegionRegistry(NativeUnit.PhysicalPixels, new FakeIosMetricsForPixels());
        Assert.Throws<ArgumentException>(() => new IosSecureRectanglesBridge(registry));
    }

    [Fact]
    public void UnreadableScreenFailsClosedWithAFullScreenCoverNeverOpen()
    {
        var main = new FakeMain { IsMain = false };
        var core = IosT.Core(main: main, screen: new FakeScreen { Fail = true });
        core.Start();
        var lane = core.SecureRegions.ClaimLane("root");
        core.SecureRegions.SetOrigin(lane, 0, 0);
        core.SecureRegions.Update(lane, "a", 0, new[] { new SecureRect(1, 1, 2, 2) });
        var ints = Ints(core.Callbacks.OnSecureRectangles(0).Bytes!);
        Assert.Equal(1, ints[1]);
        Assert.Equal(int.MaxValue, ints[4]);
    }

    [Fact]
    public void OffMainUsesTheCachedScreenAndNeverReadsUiKit()
    {
        var main = new FakeMain { IsMain = true };
        var screen = new FakeScreen();
        var core = IosT.Core(main: main, screen: screen);
        core.Start(); // primes on main: one read
        var lane = core.SecureRegions.ClaimLane("root");
        core.SecureRegions.SetOrigin(lane, 0, 0);
        core.SecureRegions.Update(lane, "a", 0, new[] { new SecureRect(0, 0, 10, 10) });
        var reads = screen.Reads;
        main.IsMain = false;
        screen.Geometry = new DisplayGeometry(1, 1, 1); // would change the answer if read
        var ints = Ints(core.Callbacks.OnSecureRectangles(0).Bytes!);
        Assert.Equal(reads, screen.Reads);
        Assert.Equal(new[] { 0, 0, 10, 10 }, ints[2..6]);
    }

    [Fact]
    public void FirstOffMainCallPrimesThroughAnAsyncPostAndDoesNotBlock()
    {
        var main = new FakeMain { IsMain = false };
        var screen = new FakeScreen();
        var core = IosT.Core(main: main, screen: screen);
        core.Start();
        Assert.Equal(0, screen.Reads);
        Assert.Single(main.Posted);
        main.IsMain = true;
        main.RunPosted();
        Assert.Equal(1, screen.Reads);
    }

    [Fact]
    public void RotationOnMainIsPickedUpOnTheNextCall()
    {
        var (core, _, screen, lane) = Make();
        core.SecureRegions.Update(lane, "a", 0, new[] { new SecureRect(0, 0, 500, 100) });
        var portrait = Ints(core.Callbacks.OnSecureRectangles(0).Bytes!);
        screen.Geometry = new DisplayGeometry(844, 390, 3);
        var landscape = Ints(core.Callbacks.OnSecureRectangles(0).Bytes!);
        Assert.Equal(390, portrait[4]);
        Assert.Equal(500, landscape[4]);
    }

    // helpers
    private sealed class FakeIosMetricsForPixels : IDisplayMetrics
    {
        public DisplayGeometry GetGeometry(int displayId) => new(1, 1, 1);
    }
}
