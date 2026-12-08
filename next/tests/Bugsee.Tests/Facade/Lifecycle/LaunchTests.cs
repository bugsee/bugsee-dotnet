using System;
using System.Linq;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Lifecycle;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Internal.Options;
using BugseePlugin.Internal.Safety;
using Xunit;

namespace BugseePlugin.Tests.Facade.LifecycleArea;

/// <summary>Facade plan A1 and A2: launch, its result, and the order of the checks.</summary>
public class LaunchTests
{
    [Fact]
    public async Task WithoutANativeSdkLaunchIsUnsupportedAndNothingIsCalled()
    {
        using var log = FacadeDiagnostics.Capture();
        var rig = Rig.Android();
        rig.Native.IsAvailable = false;
        Assert.Equal(LaunchResult.Unsupported, await rig.Controller.LaunchAsync("TOKEN", null));
        Assert.Empty(rig.Native.Calls);

        var neutral = new Rig(null);
        Assert.Equal(LaunchResult.Unsupported, await neutral.Controller.LaunchAsync("TOKEN", null));
        Assert.Empty(neutral.Native.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ABlankTokenIsInvalidAndMakesNoNativeLaunchCall(string? token)
    {
        var rig = Rig.Ios();
        Assert.Equal(LaunchResult.InvalidToken, await rig.Controller.LaunchAsync(token, null));
        Assert.Equal(0, rig.Native.LaunchCount);
    }

    [Fact]
    public async Task AnAcceptedLaunchThatIsAlreadyLaunchingIsLaunchedAndCarriesTheTokenAndPlan()
    {
        var rig = Rig.Android();
        var result = await rig.Controller.LaunchAsync("TOKEN", new AndroidLaunchOptions { MaxRecordingTime = 12 });
        Assert.Equal(LaunchResult.Launched, result);
        Assert.Equal("TOKEN", rig.Native.LastLaunch!.Token);
        Assert.Equal(12, rig.Native.LastLaunch.Plan.Options[OptionKeys.Duration.Key]);
        Assert.True(rig.Native.LastLaunch.Plan.Ok);
    }

    [Fact]
    public async Task ThePlanUsesThePlatformOfTheRuntimeAndTheNdkFlagOfTheSeam()
    {
        var android = Rig.Android();
        android.Native.AndroidNdkPresent = false;
        await android.Controller.LaunchAsync("T", null);
        Assert.DoesNotContain(OptionKeys.CaptureCrashSignals.Key, android.Native.LastLaunch!.Plan.Options.Keys);

        var android2 = Rig.Android();
        await android2.Controller.LaunchAsync("T", null);
        Assert.Equal(1 | 8 | 32 | 16, android2.Native.LastLaunch!.Plan.Options[OptionKeys.CaptureCrashSignals.Key]);

        var ios = Rig.Ios();
        await ios.Controller.LaunchAsync("T", new IOSLaunchOptions { CaptureOSLogs = true });
        Assert.DoesNotContain(OptionKeys.CaptureCrashSignals.Key, ios.Native.LastLaunch!.Plan.Options.Keys);
        Assert.Equal(true, ios.Native.LastLaunch.Plan.Options[OptionKeys.CaptureLogsOsLog.Key]);
    }

    [Fact]
    public async Task TheX64ArchitectureLeavesFpeOutOfTheDefaultMaskThePlanCarries()
    {
        var rig = new Rig(NativePlatform.Ios, System.Runtime.InteropServices.Architecture.X64);
        await rig.Controller.LaunchAsync("T", null);
        Assert.Equal(CrashSignals.Abrt | CrashSignals.Ill | CrashSignals.Trap, rig.Native.LastLaunch!.Plan.CrashSignals);
    }

    [Fact]
    public async Task AcceptedButNotYetLaunchingIsDeferred()
    {
        var rig = Rig.Ios();
        rig.Native.EventsOnLaunch = Array.Empty<string>();
        Assert.Equal(LaunchResult.Deferred, await rig.Controller.LaunchAsync("TOKEN", null));
    }

    [Fact]
    public async Task AnAcceptedLaunchThatAlreadySawLaunchedIsLaunched()
    {
        var rig = Rig.Ios();
        Assert.Equal(LaunchResult.Launched, await rig.LaunchOkAsync());
        Assert.Equal(BugseeStatus.Launched, rig.Controller.Status);
    }

    [Fact]
    public async Task ARefusedLaunchIsRefused()
    {
        var rig = Rig.Android();
        rig.Native.Launch = LaunchMode.Refuse;
        Assert.Equal(LaunchResult.Refused, await rig.Controller.LaunchAsync("TOKEN", null));
    }

    [Fact]
    public async Task AThrowingNativeLaunchIsRefusedAndTheWarningNamesTheClassOnly()
    {
        using var log = FacadeDiagnostics.Capture();
        var rig = Rig.Android();
        rig.Native.Launch = LaunchMode.Throw;
        Assert.Equal(LaunchResult.Refused, await rig.Controller.LaunchAsync("TOKEN", null));
        Assert.Contains(log.Messages, m => m.Contains("InvalidOperationException"));
        Assert.DoesNotContain(log.Messages, m => m.Contains(FakeNativeLifecycle.Secret) || m.Contains("TOKEN"));
        // and the seam is not left thinking a launch is in flight
        rig.Native.Launch = LaunchMode.Accept;
        Assert.NotEqual(LaunchResult.AlreadyRunning, await rig.Controller.LaunchAsync("TOKEN", null));
    }

    [Fact]
    public async Task WhileLaunchedOrLaunchingLaunchIsAlreadyRunningAndMakesNoNativeCall()
    {
        foreach (var name in new[] { LifecycleEventNames.Launched, LifecycleEventNames.Launching })
        {
            var rig = Rig.Android();
            rig.Controller.AddStatusChanged((_, _) => { });
            rig.Native.Emit(name);
            Assert.Equal(LaunchResult.AlreadyRunning, await rig.Controller.LaunchAsync("TOKEN", null));
            Assert.Equal(0, rig.Native.LaunchCount);
        }
    }

    [Fact]
    public async Task WhileStoppingLaunchIsStopInProgress()
    {
        var rig = Rig.Android();
        rig.Controller.AddStatusChanged((_, _) => { });
        rig.Native.Emit(LifecycleEventNames.Stopping);
        Assert.Equal(LaunchResult.StopInProgress, await rig.Controller.LaunchAsync("TOKEN", null));
        Assert.Equal(0, rig.Native.LaunchCount);
    }

    [Fact]
    public async Task TheStatusIsReadFirstSoANativeLaunchedSeedIsAlreadyRunning()
    {
        var rig = Rig.Android();
        rig.Native.SeedStatus = SdkStatus.Launched;
        Assert.Equal(LaunchResult.AlreadyRunning, await rig.Controller.LaunchAsync("TOKEN", null));
        Assert.Equal(0, rig.Native.LaunchCount);
    }

    [Fact]
    public async Task ASecondLaunchWhileTheFirstIsPendingIsAlreadyRunning()
    {
        var rig = Rig.Android();
        rig.Native.Launch = LaunchMode.Pending;
        rig.Native.EventsOnLaunch = Array.Empty<string>();
        var first = rig.Controller.LaunchAsync("TOKEN", null);
        Assert.False(first.IsCompleted);
        Assert.Equal(LaunchResult.AlreadyRunning, await rig.Controller.LaunchAsync("TOKEN", null));
        Assert.Equal(1, rig.Native.LaunchCount);
        rig.Native.CompleteLaunch(true);
        Assert.Equal(LaunchResult.Deferred, await first);
    }

    [Fact]
    public async Task ALateCallbackAfterTheDeadlineChangesNothing()
    {
        var rig = Rig.Android();
        rig.Native.Launch = LaunchMode.Pending;
        rig.Native.EventsOnLaunch = Array.Empty<string>();
        var pending = rig.Controller.LaunchAsync("TOKEN", null);
        rig.Time.Advance(LifecycleTimings.Launch - TimeSpan.FromMilliseconds(1));
        Assert.False(pending.IsCompleted);
        rig.Time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(pending.IsCompleted, "the deadline did not complete the launch");
        Assert.Equal(LaunchResult.Refused, await pending);
        rig.Native.CompleteLaunch(true); // too late, ignored
        Assert.Equal(LaunchResult.Refused, await pending);
    }

    [Fact]
    public async Task TheCompletionIsUsedExactlyOnce()
    {
        var rig = Rig.Android();
        rig.Native.Launch = LaunchMode.Pending;
        rig.Native.EventsOnLaunch = new[] { LifecycleEventNames.Launching };
        var pending = rig.Controller.LaunchAsync("TOKEN", null);
        rig.Native.CompleteLaunch(true);
        rig.Native.CompleteLaunch(false);
        Assert.Equal(LaunchResult.Launched, await pending);
        Assert.Equal(0, rig.Time.ScheduledCount); // the deadline timer was disposed
    }

    [Fact]
    public async Task AnInvalidEndpointRefusesTheLaunchWithoutANativeCallAndWithoutNamingTheValue()
    {
        using var log = FacadeDiagnostics.Capture();
        var rig = Rig.Android();
        var result = await rig.Controller.LaunchAsync("TOKEN", new AndroidLaunchOptions { Endpoint = "https://user:SECRETPASS@x.example.test/v2" });
        Assert.Equal(LaunchResult.Refused, result);
        Assert.Equal(0, rig.Native.LaunchCount);
        Assert.Contains(log.Messages, m => m.Contains("Endpoint"));
        Assert.DoesNotContain(log.Messages, m => m.Contains("SECRETPASS") || m.Contains("x.example.test"));
    }

    [Fact]
    public async Task AnInvalidCrashMaskRefusesTheLaunch()
    {
        var rig = Rig.Ios();
        var result = await rig.Controller.LaunchAsync("TOKEN", new IOSLaunchOptions { CrashSignals = (BugseeCrashSignals)4096 });
        Assert.Equal(LaunchResult.Refused, result);
        Assert.Equal(0, rig.Native.LaunchCount);
    }

    [Fact]
    public async Task TheNativeLaunchIsCalledInlineOnTheCallersThread()
    {
        var rig = Rig.Ios();
        var task = rig.Controller.LaunchAsync("TOKEN", null);
        Assert.Equal(Environment.CurrentManagedThreadId, rig.Native.LaunchThreadId);
        await task;
    }

    [Fact]
    public async Task APendingLaunchThatBecomesLaunchedIsObservedByWait()
    {
        var rig = Rig.Ios();
        rig.Native.EventsOnLaunch = Array.Empty<string>();
        Assert.Equal(LaunchResult.Deferred, await rig.Controller.LaunchAsync("TOKEN", null));
        var wait = rig.Controller.WaitUntilLaunchedAsync(null, default);
        rig.Native.Emit("Launched");
        Assert.True(await wait);
    }

    [Fact]
    public async Task OptionsAreNotRememberedForRelaunchWhenTheNativeSdkRefused()
    {
        var rig = Rig.Android();
        rig.Native.Launch = LaunchMode.Refuse;
        await rig.Controller.LaunchAsync("TOKEN", null);
        Assert.Equal(LaunchResult.InvalidToken, await rig.Controller.RelaunchAsync(null));
    }

    [Fact]
    public async Task RelaunchAfterTheLaunchDeadlineStillKnowsTheToken()
    {
        // The deadline answers Refused, but the native launch may still reach Launched, so the token is kept for RelaunchAsync.
        var rig = Rig.Android();
        rig.Native.Launch = LaunchMode.Pending;
        rig.Native.EventsOnLaunch = Array.Empty<string>();
        var pending = rig.Controller.LaunchAsync("TOKEN", null);
        rig.Time.Advance(LifecycleTimings.Launch);
        Assert.Equal(LaunchResult.Refused, await pending);

        _ = rig.Controller.RelaunchAsync(null);
        Assert.Equal(2, rig.Native.LaunchCount); // it launched again with the remembered token instead of answering InvalidToken
    }

    [Fact]
    public async Task ALateRefusalAfterTheDeadlineForgetsTheToken()
    {
        var rig = Rig.Android();
        rig.Native.Launch = LaunchMode.Pending;
        rig.Native.EventsOnLaunch = Array.Empty<string>();
        var pending = rig.Controller.LaunchAsync("TOKEN", null);
        rig.Time.Advance(LifecycleTimings.Launch);
        Assert.Equal(LaunchResult.Refused, await pending);
        rig.Native.CompleteLaunch(false); // the native SDK finally says no

        Assert.Equal(LaunchResult.InvalidToken, await rig.Controller.RelaunchAsync(null));
    }
}
