using System;
using System.Collections.Generic;
using System.Linq;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;
using BugseePlugin.Tests.Facade.Core;
using Xunit;

namespace BugseePlugin.Tests.Facade.ViewHierarchy;

/// <summary>The public members of the area (CaptureViewHierarchy, SetViewHierarchyProvider) over the seam (rules 3 and 9).</summary>
public class ViewHierarchyFacadeTests
{
    public static TheoryData<object> Platforms => new() { NativePlatform.Android, NativePlatform.Ios };

    private static IDisposable Use(object platform, FakeNativeViewHierarchy fake) =>
        FacadeRuntime.Override(new FacadeRuntime(new FakeNativeCore((NativePlatform)platform)).UseViewHierarchy(fake, new FakeClock()));

    [Theory]
    [MemberData(nameof(Platforms))]
    public void CaptureViewHierarchyAsksTheNativeSdkOnceOnBothPlatforms(object platform)
    {
        var fake = new FakeNativeViewHierarchy();
        using (Use(platform, fake))
        {
            Bugsee.CaptureViewHierarchy();
            Bugsee.GetInstance().CaptureViewHierarchy();
        }
        Assert.Equal(2, fake.CaptureCalls);
    }

    [Fact]
    public void CaptureViewHierarchyWithoutANativeSdkDropsWithOneWarningAndNoNativeCall()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakeNativeViewHierarchy();
        using (FacadeRuntime.Override(new FacadeRuntime(new FakeNativeCore(null)).UseViewHierarchy(fake)))
        {
            Bugsee.CaptureViewHierarchy();
            Bugsee.CaptureViewHierarchy();
        }
        Assert.Equal(0, fake.CaptureCalls);
        var line = Assert.Single(log.Messages);
        Assert.Contains("CaptureViewHierarchy", line);
    }

    [Fact]
    public void ANativeCaptureThatThrowsNeverReachesTheApp()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakeNativeViewHierarchy { ThrowOnCapture = true };
        using (Use(NativePlatform.Android, fake))
        {
            Bugsee.CaptureViewHierarchy();
        }
        var line = Assert.Single(log.Messages);
        Assert.Contains("InvalidOperationException", line);
        Assert.DoesNotContain("SECRET", line);
    }

    [Theory]
    [MemberData(nameof(Platforms))]
    public void AnInstalledProviderIsWiredIntoThePlatformAndAnswersTheSdksRequest(object platform)
    {
        var fake = new FakeNativeViewHierarchy();
        using (Use(platform, fake))
        {
            Bugsee.SetViewHierarchyProvider(new FakeProvider(WalkHarness.Window(new FakeNode("Login"))));
            var source = Assert.IsAssignableFrom<BugseePlugin.Internal.Adapters.Droid.IViewHierarchySource>(fake.CurrentSource);
            var replies = new List<string?>();
            source.Capture(replies.Add);
            Assert.Contains("\"class_name\":\"Login\"", Assert.Single(replies));
        }
    }

    [Fact]
    public void TheWalkBudgetIsMeasuredOnTheRuntimesClockSoAnOverloadedMachineCannotTruncateATest()
    {
        // The 40 ms walk budget is real behaviour. Without an injected clock the facade tests raced the wall clock
        // (a cold JIT under parallel load can pass 40 ms and drop the child). The runtime must hand its clock to the hub.
        var fake = new FakeNativeViewHierarchy();
        var slow = new FakeClock { StepMs = 1000 }; // every read costs a second: far over budget
        using (FacadeRuntime.Override(new FacadeRuntime(new FakeNativeCore(NativePlatform.Ios)).UseViewHierarchy(fake, slow)))
        {
            Bugsee.SetViewHierarchyProvider(new FakeProvider(WalkHarness.Window(new FakeNode("Login"))));
            var replies = new List<string?>();
            fake.CurrentSource!.Capture(replies.Add);
            Assert.DoesNotContain("\"class_name\":\"Login\"", Assert.Single(replies));
        }
    }

    [Fact]
    public void ReplacingTheProviderAnswersFromTheNewOneAndNullRemovesTheSource()
    {
        var fake = new FakeNativeViewHierarchy();
        using (Use(NativePlatform.Android, fake))
        {
            Bugsee.SetViewHierarchyProvider(new FakeProvider(WalkHarness.Window(new FakeNode("First"))));
            var source = fake.CurrentSource!;
            Bugsee.SetViewHierarchyProvider(new FakeProvider(WalkHarness.Window(new FakeNode("Second"))));
            var replies = new List<string?>();
            fake.CurrentSource!.Capture(replies.Add);
            source.Capture(replies.Add);
            Assert.All(replies, r => Assert.Contains("Second", r));
            Bugsee.GetInstance().SetViewHierarchyProvider(null);
            Assert.Null(fake.CurrentSource);
        }
    }

    [Fact]
    public void WithoutANativeSdkTheProviderIsStoredNeverWiredAndWarnedAboutOnce()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakeNativeViewHierarchy();
        using (FacadeRuntime.Override(new FacadeRuntime(new FakeNativeCore(null)).UseViewHierarchy(fake, new FakeClock())))
        {
            Bugsee.SetViewHierarchyProvider(new FakeProvider(WalkHarness.Window()));
            Bugsee.SetViewHierarchyProvider(null);
            Assert.Null(FacadeRuntime.Current.ViewHierarchyHub.Provider);
        }
        Assert.Empty(fake.SourcesSet);
        Assert.Single(log.Messages);
    }

    [Fact]
    public void TheProviderIsKeptOnTheNeutralPlatformSoItCanBeReadBack()
    {
        var provider = new FakeProvider(WalkHarness.Window());
        using (FacadeRuntime.Override(new FacadeRuntime(new FakeNativeCore(null))))
        {
            Bugsee.SetViewHierarchyProvider(provider);
            Assert.Same(provider, FacadeRuntime.Current.ViewHierarchyHub.Provider);
        }
    }

    [Fact]
    public void APlatformThatThrowsWhileWiringNeverReachesTheApp()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakeNativeViewHierarchy { ThrowOnSetSource = true };
        using (Use(NativePlatform.Ios, fake))
        {
            Bugsee.SetViewHierarchyProvider(new FakeProvider(WalkHarness.Window()));
        }
        var line = Assert.Single(log.Messages);
        Assert.DoesNotContain("SECRET", line);
    }

    [Fact]
    public void TheNeutralSeamAnswersEveryQuestionWithNothing()
    {
        var n = BugseePlugin.Internal.Facade.ViewHierarchy.NeutralViewHierarchy.Instance;
        Assert.False(n.CaptureNow());
        n.SetManagedSource(null);
        Assert.False(n.Host.IsOnMainThread());
        Assert.False(n.Host.IsBlackout());
        Assert.Empty(n.SecureRegions.Snapshot());
        var results = n.Probe.Probe(new object[] { new object(), new object() });
        Assert.Equal(2, results.Length);
        Assert.All(results, r => Assert.False(r.Ok));
    }
}
