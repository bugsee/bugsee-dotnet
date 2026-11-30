using System;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Lifecycle;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Internal.Options;
using Xunit;

namespace BugseePlugin.Tests.Facade.LifecycleArea;

/// <summary>Facade plan A4 (stop) and A5 (relaunch as a managed stop plus launch).</summary>
public class StopRelaunchTests
{
    [Fact]
    public async Task StopWithoutANativeSdkCompletesAtOnceAndCallsNothing()
    {
        var rig = Rig.Android();
        rig.Native.IsAvailable = false;
        await rig.Controller.StopAsync();
        Assert.Empty(rig.Native.Calls);
    }

    [Fact]
    public async Task StopWhenNotRunningCompletesAtOnceWithoutANativeCall()
    {
        var rig = Rig.Ios();
        await rig.Controller.StopAsync();
        rig.Native.Emit("Stopped");
        await rig.Controller.StopAsync();
        Assert.Equal(0, rig.Native.StopCount);
    }

    [Fact]
    public async Task StopWhileLaunchedCallsNativeAndCompletesWhenTheSdkSaysSo()
    {
        var rig = Rig.Android();
        await rig.LaunchOkAsync();
        rig.Native.StopCompletes = false;
        var stop = rig.Controller.StopAsync();
        Assert.False(stop.IsCompleted);
        Assert.Equal(1, rig.Native.StopCount);
        rig.Native.PendingStopped!();
        await stop;
    }

    [Fact]
    public async Task ConcurrentStopsShareOneNativeCall()
    {
        var rig = Rig.Android();
        await rig.LaunchOkAsync();
        rig.Native.StopCompletes = false;
        var a = rig.Controller.StopAsync();
        var b = rig.Controller.StopAsync();
        Assert.Equal(1, rig.Native.StopCount);
        rig.Native.PendingStopped!();
        await Task.WhenAll(a, b);
    }

    [Fact]
    public async Task AStopThatNeverAnswersCompletesAtTheDeadlineAndALateAnswerIsHarmless()
    {
        var rig = Rig.Android();
        await rig.LaunchOkAsync();
        rig.Native.StopCompletes = false;
        var stop = rig.Controller.StopAsync();
        rig.Time.Advance(LifecycleTimings.Stop);
        Assert.True(stop.IsCompleted, "the deadline did not complete the stop");
        await stop;
        rig.Native.PendingStopped!();
        Assert.Equal(0, rig.Time.ScheduledCount);
    }

    [Fact]
    public async Task AThrowingNativeStopCompletesWithoutFaultingAndWithoutTheMessage()
    {
        using var log = FacadeDiagnostics.Capture();
        var rig = Rig.Android();
        await rig.LaunchOkAsync();
        rig.Native.ThrowOnStop = true;
        await rig.Controller.StopAsync();
        Assert.DoesNotContain(log.Messages, m => m.Contains(FakeNativeLifecycle.Secret));
        // a later stop is possible again
        rig.Native.ThrowOnStop = false;
        await rig.Controller.StopAsync();
        Assert.Equal(2, rig.Native.StopCount);
    }

    [Fact]
    public async Task AfterTheNativeStopCompletedTheStatusIsStoppedEvenBeforeTheStoppedEventAndALateStoppingIsIgnored()
    {
        var rig = Rig.Android();
        await rig.LaunchOkAsync();
        await rig.Controller.StopAsync();
        Assert.Equal(BugseeStatus.Stopped, rig.Controller.Status);
        rig.Native.Emit("Stopping"); // the event arrives after the completion
        Assert.Equal(BugseeStatus.Stopped, rig.Controller.Status);
        rig.Native.Emit("Stopped");
        Assert.Equal(BugseeStatus.Stopped, rig.Controller.Status);
        rig.Native.Emit("Launching"); // a new launch is believed again
        Assert.Equal(BugseeStatus.Launching, rig.Controller.Status);
        rig.Native.Emit("Stopping");
        Assert.Equal(BugseeStatus.Stopping, rig.Controller.Status);
    }

    [Fact]
    public async Task LaunchDuringAStopIsStopInProgressAndWorksAfterIt()
    {
        var rig = Rig.Android();
        await rig.LaunchOkAsync();
        rig.Native.StopCompletes = false;
        var stop = rig.Controller.StopAsync();
        Assert.Equal(LaunchResult.StopInProgress, await rig.Controller.LaunchAsync("TOKEN", null));
        rig.Native.PendingStopped!();
        await stop;
        Assert.Equal(LaunchResult.Launched, await rig.LaunchOkAsync());
    }

    // ---- relaunch ----

    [Fact]
    public async Task RelaunchNeverLaunchedIsInvalidTokenWithoutNativeCalls()
    {
        var rig = Rig.Android();
        Assert.Equal(LaunchResult.InvalidToken, await rig.Controller.RelaunchAsync(null));
        Assert.Equal(0, rig.Native.LaunchCount);
        Assert.Equal(0, rig.Native.StopCount);
    }

    [Fact]
    public async Task RelaunchStopsThenLaunchesWithTheSameTokenAndTheOptionsOfTheFirstLaunch()
    {
        var rig = Rig.Android();
        await rig.LaunchOkAsync("TOKEN", new AndroidLaunchOptions { MaxRecordingTime = 12 });
        Assert.Equal(LaunchResult.Launched, await rig.Controller.RelaunchAsync(null));
        Assert.Equal(new[] { "Start", "ReadStatus", "Refine", "Launch", "Release", "Stop", "Launch" }, rig.Native.Calls.Take7());
        Assert.Equal("TOKEN", rig.Native.LastLaunch!.Token);
        Assert.Equal(12, rig.Native.LastLaunch.Plan.Options[OptionKeys.Duration.Key]);
    }

    [Fact]
    public async Task RelaunchWithNewOptionsUsesThem()
    {
        var rig = Rig.Ios();
        await rig.LaunchOkAsync("TOKEN", new IOSLaunchOptions { MaxRecordingTime = 12 });
        await rig.Controller.RelaunchAsync(new IOSLaunchOptions { MaxRecordingTime = 30 });
        Assert.Equal(30, rig.Native.LastLaunch!.Plan.Options[OptionKeys.Duration.Key]);
    }

    [Fact]
    public async Task RelaunchWithoutANativeSdkIsUnsupported()
    {
        var rig = Rig.Ios();
        rig.Native.IsAvailable = false;
        Assert.Equal(LaunchResult.Unsupported, await rig.Controller.RelaunchAsync(null));
        Assert.Empty(rig.Native.Calls);
    }

    [Fact]
    public async Task RelaunchWorksEvenIfTheStoppedEventNeverArrives()
    {
        var rig = Rig.Android();
        await rig.LaunchOkAsync();
        rig.Native.EventsOnLaunch = new[] { LifecycleEventNames.Launching, LifecycleEventNames.Launched };
        var result = await rig.Controller.RelaunchAsync(null);
        Assert.Equal(LaunchResult.Launched, result);
        Assert.Equal(2, rig.Native.LaunchCount);
    }
}

internal static class CallListExtensions
{
    public static System.Collections.Generic.IEnumerable<string> Take7(this System.Collections.Generic.List<string> calls) =>
        System.Linq.Enumerable.Take(calls, 7);
}
