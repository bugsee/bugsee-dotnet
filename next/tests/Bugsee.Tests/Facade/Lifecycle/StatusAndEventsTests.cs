using System;
using System.Collections.Generic;
using System.Linq;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Lifecycle;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Internal.Safety;
using Xunit;

namespace BugseePlugin.Tests.Facade.LifecycleArea;

/// <summary>Facade plan A6 (status) and E1 (lifecycle events): derived only from native events, never throwing.</summary>
public class StatusAndEventsTests
{
    [Fact]
    public void StatusStartsNotLaunchedAndFollowsTheFourTransitionEvents()
    {
        var rig = Rig.Android();
        rig.Controller.AddStatusChanged((_, _) => { }); // first use starts the seam
        Assert.Equal(BugseeStatus.NotLaunched, rig.Controller.Status);
        Assert.False(rig.Controller.IsLaunched);

        rig.Native.Emit("Launching");
        Assert.Equal(BugseeStatus.Launching, rig.Controller.Status);
        rig.Native.Emit("Launched");
        Assert.Equal(BugseeStatus.Launched, rig.Controller.Status);
        Assert.True(rig.Controller.IsLaunched);
        rig.Native.Emit("Stopping");
        Assert.Equal(BugseeStatus.Stopping, rig.Controller.Status);
        rig.Native.Emit("Stopped");
        Assert.Equal(BugseeStatus.Stopped, rig.Controller.Status);
        Assert.False(rig.Controller.IsLaunched);
    }

    [Fact]
    public void OtherEventsDoNotChangeTheStatus()
    {
        var rig = Rig.Android();
        rig.Controller.AddStatusChanged((_, _) => { });
        rig.Native.Emit("Launched");
        rig.Native.Emit("BlackoutStarted");
        rig.Native.Emit("BeforeReportShown");
        rig.Native.Emit("SomethingNew");
        Assert.Equal(BugseeStatus.Launched, rig.Controller.Status);
    }

    [Fact]
    public void StatusChangedIsRaisedOncePerRealChangeWithThePreviousStatus()
    {
        var rig = Rig.Ios();
        var seen = new List<(BugseeStatus Now, BugseeStatus Before)>();
        rig.Controller.AddStatusChanged((_, e) => seen.Add((e.Status, e.PreviousStatus)));

        rig.Native.Emit("Launching");
        rig.Native.Emit("Launching"); // a repeat is not a change
        rig.Native.Emit("Launched");
        rig.Native.Emit("Stopped");

        Assert.Equal(
            new[]
            {
                (BugseeStatus.Launching, BugseeStatus.NotLaunched),
                (BugseeStatus.Launched, BugseeStatus.Launching),
                (BugseeStatus.Stopped, BugseeStatus.Launched),
            },
            seen);
    }

    [Fact]
    public void ARemovedStatusHandlerIsNotCalled()
    {
        var rig = Rig.Android();
        var count = 0;
        EventHandler<BugseeStatusChangedEventArgs> handler = (_, _) => count++;
        rig.Controller.AddStatusChanged(handler);
        rig.Native.Emit("Launching");
        rig.Controller.RemoveStatusChanged(handler);
        rig.Native.Emit("Launched");
        Assert.Equal(1, count);
    }

    [Fact]
    public void ANativeStatusReadAtStartSeedsTheStatusWithoutAChangeEvent()
    {
        var rig = Rig.Android();
        rig.Native.SeedStatus = SdkStatus.Launched;
        var raised = 0;
        rig.Controller.AddStatusChanged((_, _) => raised++);
        Assert.Equal(BugseeStatus.Launched, rig.Controller.Status);
        Assert.Equal(0, raised);
    }

    [Fact]
    public void ANotLaunchedSeedIsIgnored()
    {
        var rig = Rig.Android();
        rig.Native.SeedStatus = SdkStatus.NotLaunched;
        Assert.Equal(BugseeStatus.NotLaunched, rig.Controller.Status);
    }

    [Fact]
    public void WithoutANativeSdkTheStatusStaysNotLaunchedAndTheSeamIsNeverStarted()
    {
        var rig = Rig.Android();
        rig.Native.IsAvailable = false;
        rig.Controller.AddStatusChanged((_, _) => { });
        Assert.Equal(BugseeStatus.NotLaunched, rig.Controller.Status);
        Assert.Empty(rig.Native.Calls);

        var neutral = new Rig(null);
        Assert.Equal(BugseeStatus.NotLaunched, neutral.Controller.Status);
        Assert.Empty(neutral.Native.Calls);
    }

    [Fact]
    public void TheSeamIsStartedOnceAndOnlyWhenTheFacadeIsFirstUsed()
    {
        var rig = Rig.Android();
        Assert.Equal(0, rig.Native.StartCount);
        _ = rig.Controller.Status;
        _ = rig.Controller.IsLaunched;
        rig.Controller.SetLifecycleHandler(_ => { });
        Assert.Equal(1, rig.Native.StartCount);
    }

    [Fact]
    public void AFailingStartIsRetriedOnTheNextUseAndNeverReachesTheApp()
    {
        using var log = FacadeDiagnostics.Capture();
        var rig = Rig.Android();
        rig.Native.ThrowOnStart = true;
        Assert.Equal(BugseeStatus.NotLaunched, rig.Controller.Status);
        Assert.Equal(BugseeStatus.NotLaunched, rig.Controller.Status);
        Assert.Equal(2, rig.Native.StartCount);
        rig.Native.ThrowOnStart = false;
        _ = rig.Controller.Status;
        Assert.Equal(3, rig.Native.StartCount);
        Assert.NotNull(rig.Native.Sink);
        Assert.DoesNotContain(log.Messages, m => m.Contains(FakeNativeLifecycle.Secret));
    }

    [Fact]
    public void AThrowingStatusHandlerDoesNotStopTheOthersAndTheWarningHasNoMessage()
    {
        using var log = FacadeDiagnostics.Capture();
        var rig = Rig.Android();
        var second = 0;
        rig.Controller.AddStatusChanged((_, _) => throw new InvalidOperationException(FakeNativeLifecycle.Secret));
        rig.Controller.AddStatusChanged((_, _) => second++);
        rig.Native.Emit("Launching");
        Assert.Equal(1, second);
        Assert.Equal(BugseeStatus.Launching, rig.Controller.Status);
        Assert.NotEmpty(log.Messages);
        Assert.Contains(log.Messages, m => m.Contains("InvalidOperationException"));
        Assert.DoesNotContain(log.Messages, m => m.Contains(FakeNativeLifecycle.Secret));
    }

    // ---- E1 ----

    [Fact]
    public void ALifecycleEventIsForwardedWithNameTypeAndAdvertisedReportId()
    {
        var rig = Rig.Android();
        var seen = new List<BugseeLifecycleEventArgs>();
        rig.Controller.AddLifecycleEvent((_, e) => seen.Add(e));
        rig.Native.Emit("BeforeReportUploaded", "report-1");
        rig.Native.Emit("BlackoutStarted");

        Assert.Equal(2, seen.Count);
        Assert.Equal("BeforeReportUploaded", seen[0].Name);
        Assert.Equal(BugseeLifecycleEventType.BeforeReportUploaded, seen[0].Type);
        Assert.Equal("report-1", seen[0].ReportId);
        Assert.Equal(BugseeLifecycleEventType.BlackoutStarted, seen[1].Type);
        Assert.Null(seen[1].ReportId);
    }

    [Fact]
    public void AnUnknownEventNameIsStillForwardedWithTypeUnknown()
    {
        var rig = Rig.Ios();
        BugseeLifecycleEventArgs? seen = null;
        rig.Controller.AddLifecycleEvent((_, e) => seen = e);
        rig.Native.Emit("com.bugsee.lifecycle.FutureThing", "x", withPrefix: false);
        Assert.NotNull(seen);
        Assert.Equal("FutureThing", seen!.Name);
        Assert.Equal(BugseeLifecycleEventType.Unknown, seen.Type);
        Assert.Null(seen.ReportId);
    }

    [Fact]
    public void ARemovedLifecycleHandlerIsNotCalledAndAThrowingOneDoesNotStopTheNext()
    {
        using var log = FacadeDiagnostics.Capture();
        var rig = Rig.Android();
        var count = 0;
        EventHandler<BugseeLifecycleEventArgs> counter = (_, _) => count++;
        rig.Controller.AddLifecycleEvent((_, _) => throw new InvalidOperationException(FakeNativeLifecycle.Secret));
        rig.Controller.AddLifecycleEvent(counter);
        rig.Native.Emit("Launched");
        rig.Controller.RemoveLifecycleEvent(counter);
        rig.Native.Emit("Stopped");
        Assert.Equal(1, count);
        Assert.DoesNotContain(log.Messages, m => m.Contains(FakeNativeLifecycle.Secret));
    }

    [Fact]
    public void TheOldHandlerGetsTheTypeOfEveryKnownEventAndIsReplacedByTheNextOne()
    {
        var rig = Rig.Android();
        var first = new List<BugseeLifecycleEventType>();
        var second = new List<BugseeLifecycleEventType>();
        rig.Controller.SetLifecycleHandler(first.Add);
        rig.Native.Emit("Launched");
        rig.Native.Emit("FutureThing"); // unknown: the old enum has no value for it
        rig.Controller.SetLifecycleHandler(second.Add);
        rig.Native.Emit("Stopped");
        rig.Controller.SetLifecycleHandler(null);
        rig.Native.Emit("Launching");

        Assert.Equal(new[] { BugseeLifecycleEventType.Launched }, first);
        Assert.Equal(new[] { BugseeLifecycleEventType.Stopped }, second);
    }

    [Fact]
    public void ThrowingOldHandlerIsFailClosed()
    {
        using var log = FacadeDiagnostics.Capture();
        var rig = Rig.Android();
        rig.Controller.SetLifecycleHandler(_ => throw new InvalidOperationException(FakeNativeLifecycle.Secret));
        rig.Native.Emit("Launched");
        Assert.Equal(BugseeStatus.Launched, rig.Controller.Status);
        Assert.DoesNotContain(log.Messages, m => m.Contains(FakeNativeLifecycle.Secret));
    }

    // ---- the mapper ----

    [Fact]
    public void EveryNativeEventNameMapsToTheEnumMemberOfTheSameName()
    {
        foreach (var name in LifecycleEventNames.All)
        {
            var args = LifecycleEventMapper.ToArgs(LifecycleDispatcher.Classify(LifecycleEventNames.Prefix + name, null));
            Assert.Equal(name, args.Name);
            Assert.NotEqual(BugseeLifecycleEventType.Unknown, args.Type);
            Assert.Equal(name, args.Type.ToString());
        }
    }

    [Fact]
    public void TheReportIdIsOnlyAdvertisedByTheEventsThatCarryOne()
    {
        foreach (var name in LifecycleEventNames.All)
        {
            var args = LifecycleEventMapper.ToArgs(LifecycleDispatcher.Classify(LifecycleEventNames.Prefix + name, "id-9"));
            var carries = LifecycleEventNames.ReportIdCarrying.Contains(name);
            Assert.Equal(carries ? "id-9" : null, args.ReportId);
        }
    }

    [Fact]
    public void TheObsoleteOldValuesAreNeverProduced()
    {
#pragma warning disable CS0618
        var obsolete = new[] { BugseeLifecycleEventType.Started, BugseeLifecycleEventType.Resumed, BugseeLifecycleEventType.Paused };
#pragma warning restore CS0618
        foreach (var name in LifecycleEventNames.All.Concat(new[] { "Started", "Resumed", "Paused", "Whatever" }))
        {
            var args = LifecycleEventMapper.ToArgs(LifecycleDispatcher.Classify(LifecycleEventNames.Prefix + name, null));
            Assert.DoesNotContain(args.Type, obsolete);
        }
    }

    [Fact]
    public void TheOldFeedbackNamesMapToTheirTypesIfTheSdkEverSendsThem()
    {
        Assert.Equal(BugseeLifecycleEventType.BeforeFeedbackShown, LifecycleEventMapper.ToArgs(LifecycleDispatcher.Classify(LifecycleEventNames.Prefix + "BeforeFeedbackShown", null)).Type);
        Assert.Equal(BugseeLifecycleEventType.AfterFeedbackShown, LifecycleEventMapper.ToArgs(LifecycleDispatcher.Classify(LifecycleEventNames.Prefix + "AfterFeedbackShown", null)).Type);
    }

    // ---- A13: identity refinement at first use ----

    [Fact]
    public void FirstUseRefinesTheIdentityOnceWithTheWrapperVersionAndTheRuntimeFacts()
    {
        var rig = Rig.Android();
        rig.Probe.MauiVersion = "8.0.100";
        _ = rig.Controller.Status;
        _ = rig.Controller.Status;
        Assert.Equal(1, rig.Native.RefineCount);
        Assert.Equal("1.2.3", rig.Native.RefinedVersion);
        Assert.Equal("8.0.100", rig.Native.RefinedContext!["maui"]);
        Assert.Equal(".NET 8.0.11", rig.Native.RefinedContext["dotnet"]);
        Assert.Equal("jit", rig.Native.RefinedContext["runtime"]);
        Assert.Equal("debug", rig.Native.RefinedContext["configuration"]);
        Assert.Equal(new[] { "Start", "ReadStatus", "Refine" }, rig.Native.Calls.Take(3));
    }

    [Fact]
    public void AFailingRefineIsSwallowedAndNotRetriedEveryCall()
    {
        using var log = FacadeDiagnostics.Capture();
        var rig = Rig.Android();
        rig.Native.ThrowOnRefine = true;
        Assert.Equal(BugseeStatus.NotLaunched, rig.Controller.Status);
        _ = rig.Controller.Status;
        Assert.Equal(1, rig.Native.RefineCount);
        Assert.DoesNotContain(log.Messages, m => m.Contains(FakeNativeLifecycle.Secret));
    }
}
