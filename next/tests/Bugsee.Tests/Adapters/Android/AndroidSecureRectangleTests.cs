using System;
using System.Linq;
using BugseePlugin.Internal.Adapters.Droid;
using BugseePlugin.Internal.Privacy;
using Xunit;

namespace BugseePlugin.Tests.Adapters.Android;

public class AndroidSecureRectangleTests
{
    private static SecureRect R(double l, double t, double r, double b) => new(l, t, r, b);

    private static LaneToken Lane(Harness h, params SecureRect[] rects)
    {
        var token = h.Registry.ClaimLane("root");
        h.Registry.SetOrigin(token, 0, 0);
        h.Registry.Update(token, "owner", 0, rects);
        return token;
    }

    [Fact]
    public void RectanglesAreInPhysicalPixelsNotManagedUnits()
    {
        var h = new Harness(); // density 2.5
        Lane(h, R(10, 20, 30, 40));
        h.Core.SecureRectangles.Publish(0);
        var (display, buffer) = Assert.Single(h.Native.Published);
        Assert.Equal(0, display);
        Assert.Equal(new[] { 1, 1, 25, 50, 75, 100 }, buffer);
    }

    [Fact]
    public void TheFirstPublicationCrossesEvenWhenEmptyAndAnUnchangedSetDoesNotCrossAgain()
    {
        var h = new Harness();
        Assert.True(h.Core.SecureRectangles.Publish(0));
        Assert.Equal(new[] { 1, 0 }, h.Native.Published.Single().Buffer);
        Assert.False(h.Core.SecureRectangles.Publish(0));
        Assert.Single(h.Native.Published);
    }

    [Fact]
    public void AChangeMovesTheVersionAndPublishesAgain()
    {
        var h = new Harness();
        var token = Lane(h, R(0, 0, 10, 10));
        h.Core.SecureRectangles.Publish(0);
        h.Registry.Update(token, "owner", 0, new[] { R(0, 0, 10, 10), R(20, 20, 30, 30) });
        h.Core.SecureRectangles.Publish(0);
        Assert.Equal(1, h.Native.Published[0].Buffer![0]);
        Assert.Equal(2, h.Native.Published[1].Buffer![0]);
        Assert.Equal(2, h.Native.Published[1].Buffer![1]);
    }

    [Fact]
    public void ADensityChangeAloneMovesTheVersion()
    {
        var h = new Harness();
        Lane(h, R(0, 0, 10, 10));
        h.Core.SecureRectangles.Publish(0);
        h.Displays.Set(0, new DisplayGeometry(1080, 2400, 3.0));
        Assert.True(h.Core.SecureRectangles.Publish(0));
        Assert.Equal(new[] { 2, 1, 0, 0, 30, 30 }, h.Native.Published[1].Buffer);
    }

    [Fact]
    public void TheUnionOfTwoOwnersIsPublishedAndDuplicatesCollapse()
    {
        var h = new Harness();
        var token = h.Registry.ClaimLane("root");
        h.Registry.SetOrigin(token, 0, 0);
        h.Registry.Update(token, "a", 0, new[] { R(0, 0, 10, 10) });
        h.Registry.Update(token, "b", 0, new[] { R(0, 0, 10, 10), R(40, 40, 50, 50) });
        h.Core.SecureRectangles.Publish(0);
        Assert.Equal(2, h.Native.Published.Single().Buffer![1]);
    }

    [Fact]
    public void EachDisplayHasItsOwnVersionAndBuffer()
    {
        var h = new Harness();
        h.Displays.Set(1, new DisplayGeometry(800, 600, 1.0));
        var token = h.Registry.ClaimLane("root");
        h.Registry.SetOrigin(token, 0, 0);
        h.Registry.Update(token, "o", 0, new[] { R(0, 0, 10, 10) });
        h.Registry.Update(token, "o", 1, new[] { R(5, 5, 6, 6) });
        Assert.Equal(2, h.Core.SecureRectangles.PublishAll());
        Assert.Equal(new[] { 0, 1 }, h.Native.Published.Select(p => p.Display));
        Assert.Equal(new[] { 1, 1, 0, 0, 25, 25 }, h.Native.Published[0].Buffer);
        Assert.Equal(new[] { 1, 1, 5, 5, 6, 6 }, h.Native.Published[1].Buffer);
    }

    [Fact]
    public void UnreadableGeometryPublishesTheFailClosedRectangle()
    {
        var h = new Harness();
        Lane(h, R(0, 0, 10, 10));
        h.Displays.Throw = true;
        h.Core.SecureRectangles.Publish(0);
        var buffer = h.Native.Published.Single().Buffer!;
        Assert.Equal(new[] { 1, 1, 0, 0, int.MaxValue, int.MaxValue }, buffer);
    }

    [Fact]
    public void AFailedNativePublishIsRetriedOnTheNextCallEvenThoughTheRegistryCountedItPublished()
    {
        var h = new Harness();
        Lane(h, R(0, 0, 10, 10));
        h.Native.ThrowOnPublish = true;
        Assert.Throws<InvalidOperationException>(() => h.Core.SecureRectangles.Publish(0));
        h.Native.ThrowOnPublish = false;
        Assert.True(h.Core.SecureRectangles.Publish(0));
        Assert.Single(h.Native.Published);
        Assert.False(h.Core.SecureRectangles.Publish(0));
    }

    [Fact]
    public void AThrowingCrossingClearsAnEarlierRecordSoTheNextCallCrossesEvenWithoutAChange()
    {
        var h = new Harness();
        Lane(h, R(0, 0, 10, 10));
        Assert.True(h.Core.SecureRectangles.Publish(0));
        h.Registry.Update(h.Registry.ClaimLane("other"), "o", 0, new[] { R(1, 1, 2, 2) });
        h.Native.ThrowOnPublish = true;
        Assert.Throws<InvalidOperationException>(() => h.Core.SecureRectangles.Publish(0));
        h.Native.ThrowOnPublish = false;
        Assert.True(h.Core.SecureRectangles.Publish(0));
        Assert.False(h.Core.SecureRectangles.Publish(0));
    }

    [Fact]
    public async System.Threading.Tasks.Task AnOlderSetCannotLandAfterANewerOne()
    {
        var h = new Harness();
        var token = Lane(h, R(0, 0, 10, 10));
        var hold = new System.Threading.ManualResetEventSlim();
        var entered = new System.Threading.ManualResetEventSlim();
        var first = true;
        h.Native.OnPublish = (_, _) =>
        {
            if (!first) return;
            first = false;
            entered.Set();
            hold.Wait(TimeSpan.FromSeconds(10)); // the slow crossing of the older set
        };
        var older = System.Threading.Tasks.Task.Run(() => h.Core.SecureRectangles.Publish(0));
        System.Threading.Tasks.Task<bool>? newer = null;
        try
        {
            Assert.True(entered.Wait(TimeSpan.FromSeconds(10)));
            h.Registry.Update(token, "owner", 0, new[] { R(0, 0, 10, 10), R(20, 20, 30, 30) });
            newer = System.Threading.Tasks.Task.Run(() => h.Core.SecureRectangles.Publish(0));
            await System.Threading.Tasks.Task.WhenAny(newer, System.Threading.Tasks.Task.Delay(300));
        }
        finally
        {
            hold.Set();
        }
        Assert.True(await older);
        Assert.True(await newer!);
        Assert.Equal(new[] { 1, 2 }, h.Native.Published.Select(p => p.Buffer![0]));
        Assert.Equal(2, h.Native.Published.Last().Buffer![0]);
    }

    [Fact]
    public void OneFailingDisplayDoesNotStopTheOthersAndTheErrorCarriesNoMessage()
    {
        var h = new Harness();
        h.Displays.Set(1, new DisplayGeometry(800, 600, 1.0));
        h.Native.ThrowOnPublish = true;
        var error = Assert.Throws<InvalidOperationException>(() => h.Core.SecureRectangles.PublishAll());
        Assert.DoesNotContain("native secret text", error.Message);
    }

    [Fact]
    public void ThePublisherRefusesAPointsRegistry()
    {
        var h = new Harness();
        var points = new SecureRegionRegistry(NativeUnit.Points, h.Displays);
        Assert.Throws<ArgumentException>(() => new AndroidSecureRectanglePublisher(points, h.Native, h.Displays));
    }

    [Fact]
    public void EachPublishedBufferIsAFreshArray()
    {
        var h = new Harness();
        Lane(h, R(0, 0, 10, 10));
        h.Core.SecureRectangles.Publish(0);
        var first = h.Native.Published[0].Buffer!;
        first[0] = 99;
        Assert.Equal(1, h.Registry.GetSnapshot(0).Version);
    }
}
