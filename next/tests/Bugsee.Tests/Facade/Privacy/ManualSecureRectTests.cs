using System;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Privacy;
using BugseePlugin.Tests.Facade.Data;
using Xunit;

namespace BugseePlugin.Tests.Facade.Privacy;

/// <summary>
/// Plan K2 and open question 4: manual secure rectangles are device-independent units (dp on Android, points on iOS)
/// relative to the window origin, held by the registry under one "manual" owner and converted per platform.
/// </summary>
public class ManualSecureRectTests
{
    private static IntRect Native(int l, int t, int r, int b) => new(l, t, r, b);

    [Fact]
    public void OnIosTheNumbersAreUsedAsPointsAndTheScaleIsNotApplied()
    {
        var fake = new FakePrivacy(NativeUnit.Points, density: 3);
        using (P3Runtime.With(privacy: fake))
        {
            Bugsee.AddSecureRect(new BugseeSecureRect(10, 20, 100, 50));
            Assert.Equal(new[] { Native(10, 20, 110, 70) }, fake.Served);
        }
    }

    [Fact]
    public void OnAndroidTheNumbersAreDpAndAreScaledToPixelsByTheDensity()
    {
        var fake = new FakePrivacy(NativeUnit.PhysicalPixels, density: 2);
        using (P3Runtime.With(privacy: fake))
        {
            Bugsee.AddSecureRect(new BugseeSecureRect(10, 20, 100, 50));
            Assert.Equal(new[] { Native(20, 40, 220, 140) }, fake.Served);
        }
    }

    [Fact]
    public void ADensityChangeIsPickedUpWithoutReAdding()
    {
        var fake = new FakePrivacy(NativeUnit.PhysicalPixels, density: 1);
        using (P3Runtime.With(privacy: fake))
        {
            Bugsee.AddSecureRect(new BugseeSecureRect(10, 10, 10, 10));
            Assert.Equal(new[] { Native(10, 10, 20, 20) }, fake.Served);
            fake.Metrics.Set(0, new DisplayGeometry(10000, 10000, 3));
            Assert.Equal(new[] { Native(30, 30, 60, 60) }, fake.Served);
        }
    }

    [Fact]
    public void EveryChangePublishesOnceAndAnEqualAddIsNotAChange()
    {
        var fake = new FakePrivacy();
        using (P3Runtime.With(privacy: fake))
        {
            Bugsee.AddSecureRect(new BugseeSecureRect(1, 1, 5, 5));
            Assert.Equal(1, fake.Publishes);
            Bugsee.AddSecureRect(new BugseeSecureRect(1, 1, 5, 5));
            Assert.Equal(1, fake.Publishes);
            Assert.Single(Bugsee.GetAllSecureRects());
            Bugsee.AddSecureRect(new BugseeSecureRect(50, 50, 5, 5));
            Assert.Equal(2, fake.Publishes);
            Assert.Equal(2, fake.Served.Count);
        }
    }

    [Fact]
    public void RemoveTakesAnEqualRectangleAndAnUnknownOneChangesNothing()
    {
        var fake = new FakePrivacy();
        using (P3Runtime.With(privacy: fake))
        {
            Bugsee.AddSecureRect(new BugseeSecureRect(1, 1, 5, 5));
            Bugsee.AddSecureRect(new BugseeSecureRect(50, 50, 5, 5));
            var before = fake.Publishes;
            Bugsee.RemoveSecureRect(new BugseeSecureRect(9, 9, 9, 9));
            Assert.Equal(before, fake.Publishes);
            Bugsee.RemoveSecureRect(new BugseeSecureRect(1, 1, 5, 5));
            Assert.Equal(before + 1, fake.Publishes);
            Assert.Equal(new[] { Native(50, 50, 55, 55) }, fake.Served);
            var left = Assert.Single(Bugsee.GetAllSecureRects());
            Assert.Equal((50, 50, 5, 5), (left.X, left.Y, left.Width, left.Height));
        }
    }

    [Fact]
    public void RemoveAllClearsEverythingAndPublishes()
    {
        var fake = new FakePrivacy();
        using (P3Runtime.With(privacy: fake))
        {
            Bugsee.AddSecureRect(new BugseeSecureRect(1, 1, 5, 5));
            var before = fake.Publishes;
            Bugsee.RemoveAllSecureRects();
            Assert.Empty(Bugsee.GetAllSecureRects());
            Assert.Empty(fake.Served);
            Assert.Equal(before + 1, fake.Publishes);
            Bugsee.RemoveAllSecureRects();
            Assert.Equal(before + 1, fake.Publishes);
        }
    }

    [Fact]
    public void GetAllReturnsRectanglesInInsertionOrderAsACopy()
    {
        var fake = new FakePrivacy();
        using (P3Runtime.With(privacy: fake))
        {
            Bugsee.AddSecureRect(new BugseeSecureRect(30, 1, 5, 5));
            Bugsee.AddSecureRect(new BugseeSecureRect(10, 1, 5, 5));
            var all = Bugsee.GetAllSecureRects();
            Assert.Equal(new[] { 30, 10 }, new[] { all[0].X, all[1].X });
            all[0] = new BugseeSecureRect(0, 0, 1, 1);
            Assert.Equal(30, Bugsee.GetAllSecureRects()[0].X);
        }
    }

    [Fact]
    public void ARectangleWithoutAreaOrNullIsRejectedWithoutChangingAnything()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakePrivacy();
        using (P3Runtime.With(privacy: fake))
        {
            Bugsee.AddSecureRect(null!);
            Bugsee.AddSecureRect(new BugseeSecureRect(1, 1, 0, 5));
            Bugsee.AddSecureRect(new BugseeSecureRect(1, 1, 5, -2));
            Assert.Empty(Bugsee.GetAllSecureRects());
            Assert.Equal(0, fake.Publishes);
        }
        Assert.Equal(3, log.Messages.Count);
        Assert.All(log.Messages, m => Assert.Contains("'rect'", m));
    }

    private sealed class ThrowingRect : IBugseeSecureRect
    {
        public int X => throw new InvalidOperationException("RECT-SECRET-1");
        public int Y => 0;
        public int Width => 5;
        public int Height => 5;
    }

    [Fact]
    public void AnAppRectangleThatThrowsIsDroppedAndNeverLeaksItsText()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakePrivacy();
        using (P3Runtime.With(privacy: fake))
        {
            Bugsee.AddSecureRect(new ThrowingRect());
            Bugsee.RemoveSecureRect(new ThrowingRect());
            Assert.Empty(Bugsee.GetAllSecureRects());
        }
        Assert.Equal(2, log.Messages.Count);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
        Assert.All(log.Messages, m => Assert.Contains("a callback you supplied", m));
    }

    [Fact]
    public void ConcurrentAddsKeepEveryRectangleAndPublishForEach()
    {
        var fake = new FakePrivacy();
        using (P3Runtime.With(privacy: fake))
        {
            var rt = FacadeRuntime.Current;
            System.Threading.Tasks.Parallel.For(0, 300, i =>
            {
                using (FacadeRuntime.Override(rt))
                {
                    Bugsee.AddSecureRect(new BugseeSecureRect(i * 2, 0, 1, 1));
                }
            });
            Assert.Equal(300, Bugsee.GetAllSecureRects().Length);
            Assert.Equal(300, fake.Served.Count);
            Assert.Equal(300, fake.Publishes);
        }
    }

    [Fact]
    public void OtherOwnersRectanglesSurviveRemoveAllAndShareTheUnion()
    {
        var fake = new FakePrivacy();
        using (P3Runtime.With(privacy: fake))
        {
            var lane = fake.Registry.ClaimLane("control-1");
            fake.Registry.SetOrigin(lane, 0, 0);
            fake.Registry.Update(lane, "control", 0, new[] { new SecureRect(100, 100, 120, 120) });
            Bugsee.AddSecureRect(new BugseeSecureRect(1, 1, 5, 5));
            Assert.Equal(2, fake.Served.Count);
            Bugsee.RemoveAllSecureRects();
            Assert.Equal(new[] { Native(100, 100, 120, 120) }, fake.Served);
        }
    }

    [Fact]
    public void ARectangleIsReAddedWhenSomeoneElseSupersededTheManualLane()
    {
        var fake = new FakePrivacy();
        using (P3Runtime.With(privacy: fake))
        {
            Bugsee.AddSecureRect(new BugseeSecureRect(1, 1, 5, 5));
            fake.Registry.ClaimLane("manual"); // supersedes the lane: its rectangles are gone
            Assert.Empty(fake.Served);
            Bugsee.AddSecureRect(new BugseeSecureRect(50, 50, 5, 5));
            Assert.Equal(2, fake.Served.Count);
            Assert.Equal(2, Bugsee.GetAllSecureRects().Length);
        }
    }

    [Fact]
    public void ARectangleBeyondTheDisplayIsClampedAndFarOffscreenOneServesNothing()
    {
        var fake = new FakePrivacy(width: 100, height: 100);
        using (P3Runtime.With(privacy: fake))
        {
            Bugsee.AddSecureRect(new BugseeSecureRect(90, 90, 50, 50));
            Assert.Equal(new[] { Native(90, 90, 100, 100) }, fake.Served);
            Bugsee.AddSecureRect(new BugseeSecureRect(500, 500, 5, 5));
            Assert.Single(fake.Served);
            Assert.Equal(2, Bugsee.GetAllSecureRects().Length);
        }
    }

    [Fact]
    public void TheInstanceFormSharesTheState()
    {
        var fake = new FakePrivacy();
        using (P3Runtime.With(privacy: fake))
        {
            var instance = Bugsee.GetInstance();
            instance.AddSecureRect(new BugseeSecureRect(1, 1, 5, 5));
            Assert.Single(Bugsee.GetAllSecureRects());
            Assert.Single(instance.GetAllSecureRects());
            instance.RemoveSecureRect(new BugseeSecureRect(1, 1, 5, 5));
            Assert.Empty(instance.GetAllSecureRects());
            instance.AddSecureRect(new BugseeSecureRect(1, 1, 5, 5));
            instance.RemoveAllSecureRects();
            Assert.Empty(Bugsee.GetAllSecureRects());
        }
    }

    [Fact]
    public void ANativeFailureNeverReachesTheAppAndNeverLeaksItsText()
    {
        using var log = FacadeDiagnostics.Capture();
        using (P3Runtime.With(privacy: new FakePrivacy { Throws = true }))
        {
            Bugsee.AddSecureRect(new BugseeSecureRect(1, 1, 5, 5));
            Bugsee.RemoveSecureRect(new BugseeSecureRect(1, 1, 5, 5));
            Assert.Empty(Bugsee.GetAllSecureRects());
            Bugsee.RemoveAllSecureRects();
        }
        Assert.Equal(4, log.Messages.Count);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Fact]
    public void WithoutANativeSdkTheRectanglesAreKeptInMemory()
    {
        using (P3Runtime.With(platform: null))
        {
            Bugsee.AddSecureRect(new BugseeSecureRect(1, 2, 3, 4));
            var all = Bugsee.GetAllSecureRects();
            Assert.Equal((1, 2, 3, 4), (all[0].X, all[0].Y, all[0].Width, all[0].Height));
            Bugsee.RemoveSecureRect(new BugseeSecureRect(1, 2, 3, 4));
            Assert.Empty(Bugsee.GetAllSecureRects());
            Bugsee.AddSecureRect(new BugseeSecureRect(1, 2, 3, 4));
            Bugsee.RemoveAllSecureRects();
            Assert.Empty(Bugsee.GetAllSecureRects());
        }
    }

    [Fact]
    public void TheFloatConstructorTruncatesTowardZeroAsBefore()
    {
        var r = new BugseeSecureRect(1.9f, 2.9f, 3.9f, -4.9f);
        Assert.Equal((1, 2, 3, -4), (r.X, r.Y, r.Width, r.Height));
    }
}
