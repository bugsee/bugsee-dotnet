using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Lifecycle;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Internal.Options;
using Xunit;

namespace BugseePlugin.Tests.Facade.LifecycleArea;

/// <summary>Facade plan A3 (wait), A9 (delete), A8 (option reads) and A10 (versions).</summary>
public class WaitDeleteReadTests
{
    // ---- A3 ----

    [Fact]
    public async Task WaitWithoutANativeSdkIsFalseAtOnce()
    {
        var rig = Rig.Android();
        rig.Native.IsAvailable = false;
        Assert.False(await rig.Controller.WaitUntilLaunchedAsync(null, default));
        Assert.Equal(0, rig.Time.ScheduledCount);
    }

    [Fact]
    public async Task WaitWhenAlreadyLaunchedIsTrueAtOnce()
    {
        var rig = Rig.Ios();
        await rig.LaunchOkAsync();
        Assert.True(await rig.Controller.WaitUntilLaunchedAsync(TimeSpan.FromSeconds(5), default));
        Assert.Equal(0, rig.Time.ScheduledCount);
    }

    [Fact]
    public async Task EveryWaiterCompletesTrueWhenLaunchedArrives()
    {
        var rig = Rig.Android();
        var a = rig.Controller.WaitUntilLaunchedAsync(null, default);
        var b = rig.Controller.WaitUntilLaunchedAsync(TimeSpan.FromSeconds(30), default);
        Assert.False(a.IsCompleted);
        Assert.False(b.IsCompleted);
        rig.Native.Emit("Launching");
        Assert.False(a.IsCompleted);
        rig.Native.Emit("Launched");
        Assert.True(await a);
        Assert.True(await b);
        Assert.Equal(0, rig.Time.ScheduledCount);
    }

    [Fact]
    public async Task WaitTimesOutFalseWhenTheDeadlinePassesAndALaterLaunchedChangesNothing()
    {
        var rig = Rig.Android();
        var wait = rig.Controller.WaitUntilLaunchedAsync(TimeSpan.FromSeconds(10), default);
        rig.Time.Advance(TimeSpan.FromSeconds(9));
        Assert.False(wait.IsCompleted);
        rig.Time.Advance(TimeSpan.FromSeconds(1));
        Assert.True(wait.IsCompleted, "the timeout did not complete the wait");
        Assert.False(await wait);
        rig.Native.Emit("Launched");
        Assert.False(await wait);
    }

    [Fact]
    public async Task WaitWithoutATimeoutKeepsWaiting()
    {
        var rig = Rig.Android();
        var wait = rig.Controller.WaitUntilLaunchedAsync(null, default);
        rig.Time.Advance(TimeSpan.FromHours(10));
        Assert.False(wait.IsCompleted);
        rig.Native.Emit("Launched");
        Assert.True(await wait);
    }

    [Fact]
    public async Task ACancelledWaitCompletesFalseNotCancelledAndReleasesItsTimer()
    {
        var rig = Rig.Android();
        using var cts = new CancellationTokenSource();
        var wait = rig.Controller.WaitUntilLaunchedAsync(TimeSpan.FromSeconds(30), cts.Token);
        cts.Cancel();
        Assert.True(wait.IsCompleted, "cancellation did not complete the wait");
        Assert.False(await wait);
        Assert.False(wait.IsCanceled);
        Assert.Equal(0, rig.Time.ScheduledCount);
    }

    [Fact]
    public async Task AnAlreadyCancelledTokenIsFalseAtOnce()
    {
        var rig = Rig.Android();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.False(await rig.Controller.WaitUntilLaunchedAsync(null, cts.Token));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task AZeroOrNegativeTimeoutIsAPlainStatusCheck(int seconds)
    {
        var rig = Rig.Android();
        Assert.False(await rig.Controller.WaitUntilLaunchedAsync(TimeSpan.FromSeconds(seconds), default));
        await rig.LaunchOkAsync();
        Assert.True(await rig.Controller.WaitUntilLaunchedAsync(TimeSpan.FromSeconds(seconds), default));
        Assert.Equal(0, rig.Time.ScheduledCount);
    }

    // ---- A9 ----

    [Fact]
    public async Task DeleteWithoutANativeSdkIsFalseAndCallsNothing()
    {
        var rig = Rig.Android();
        rig.Native.IsAvailable = false;
        Assert.False(await rig.Controller.DeleteCollectedDataAsync(true, false));
        Assert.Empty(rig.Native.Calls);
    }

    [Theory]
    [InlineData("Launched")]
    [InlineData("Launching")]
    [InlineData("Stopping")]
    public async Task DeleteWhileTheSdkIsRunningIsFalseAtOnceWithoutANativeCall(string eventName)
    {
        var rig = Rig.Android();
        rig.Controller.AddStatusChanged((_, _) => { });
        rig.Native.Emit(eventName);
        Assert.False(await rig.Controller.DeleteCollectedDataAsync(true, false));
        Assert.Equal(0, rig.Native.DeleteCount);
    }

    [Fact]
    public async Task DeleteWhenNotRunningPassesTheFlagsAndTheResultThrough()
    {
        var rig = Rig.Ios();
        rig.Native.DeleteResult = true;
        Assert.True(await rig.Controller.DeleteCollectedDataAsync(true, true));
        Assert.Equal((true, true), rig.Native.LastDelete);
        rig.Native.DeleteResult = false;
        Assert.False(await rig.Controller.DeleteCollectedDataAsync(false, true));
        Assert.Equal((false, true), rig.Native.LastDelete);
    }

    [Fact]
    public async Task DeleteWorksAfterAStop()
    {
        var rig = Rig.Android();
        await rig.LaunchOkAsync();
        await rig.Controller.StopAsync();
        Assert.True(await rig.Controller.DeleteCollectedDataAsync(true, false));
    }

    [Fact]
    public async Task DeleteThatNeverAnswersIsFalseAfterTheCapAndALateAnswerIsIgnored()
    {
        var rig = Rig.Ios();
        rig.Native.DeleteCompletes = false;
        var pending = rig.Controller.DeleteCollectedDataAsync(true, false);
        rig.Time.Advance(LifecycleTimings.Delete - TimeSpan.FromMilliseconds(1));
        Assert.False(pending.IsCompleted);
        rig.Time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(pending.IsCompleted, "the deadline did not complete the delete");
        Assert.False(await pending);
        rig.Native.PendingDeleted!(true);
        Assert.False(await pending);
        Assert.Equal(TimeSpan.FromMilliseconds(1500), LifecycleTimings.Delete);
    }

    [Fact]
    public async Task AThrowingDeleteIsFalseAndTheWarningHasNoMessage()
    {
        using var log = FacadeDiagnostics.Capture();
        var rig = Rig.Ios();
        rig.Native.ThrowOnDelete = true;
        Assert.False(await rig.Controller.DeleteCollectedDataAsync(true, false));
        Assert.DoesNotContain(log.Messages, m => m.Contains(FakeNativeLifecycle.Secret));
    }

    // ---- A8 ----

    [Fact]
    public void LaunchOptionsAreReadFromTheSdkWithoutTheHiddenKeys()
    {
        var rig = Rig.Ios();
        rig.Native.LaunchOptions = new Dictionary<string, object?>
        {
            [OptionKeys.Duration.Key] = 30,
            [OptionKeys.HiddenEndpoint.Key] = "https://ingest.example.test",
            [OptionKeys.WrapperInfo.Key] = new Dictionary<string, object>(),
        };
        var options = rig.Controller.GetLaunchOptions(host: false);
        Assert.Equal(30, options[OptionKeys.Duration.Key]);
        Assert.Single(options);
        Assert.Equal(new[] { false }, rig.Native.ReadOptionHostFlags);
    }

    [Fact]
    public void TheHostOptionsAreTheSecondRead()
    {
        var rig = Rig.Android();
        rig.Native.HostOptions = new Dictionary<string, object?> { ["a"] = 1 };
        Assert.Equal(1, rig.Controller.GetLaunchOptions(host: true)["a"]);
        Assert.Equal(new[] { true }, rig.Native.ReadOptionHostFlags);
    }

    [Fact]
    public void ANullNullValueOrAThrowingReadYieldsAnEmptyDictionary()
    {
        using var log = FacadeDiagnostics.Capture();
        var rig = Rig.Android();
        Assert.Empty(rig.Controller.GetLaunchOptions(false));
        rig.Native.LaunchOptions = new Dictionary<string, object?> { ["k"] = null };
        Assert.Empty(rig.Controller.GetLaunchOptions(false));
        rig.Native.ThrowOnReadOptions = true;
        Assert.Empty(rig.Controller.GetLaunchOptions(false));
        Assert.DoesNotContain(log.Messages, m => m.Contains(FakeNativeLifecycle.Secret));
    }

    [Fact]
    public void WithoutANativeSdkTheOptionsAreEmptyAndNothingIsRead()
    {
        var rig = Rig.Android();
        rig.Native.IsAvailable = false;
        Assert.Empty(rig.Controller.GetLaunchOptions(false));
        Assert.Empty(rig.Native.Calls);
    }

    [Fact]
    public void TheReturnedDictionaryIsACopyTheCallerCannotUseToChangeTheSdkView()
    {
        var rig = Rig.Android();
        var source = new Dictionary<string, object?> { ["a"] = 1 };
        rig.Native.LaunchOptions = source;
        var copy = rig.Controller.GetLaunchOptions(false);
        Assert.NotSame(source, copy);
        Assert.False(copy is Dictionary<string, object?>);
    }

    // ---- A10 ----

    [Fact]
    public void VersionCombinesTheWrapperVersionAndTheNativeOnes()
    {
        var rig = new Rig(Internal.Safety.NativePlatform.Android, wrapperVersion: "1.2.3");
        var v = rig.Controller.Version;
        Assert.Equal("1.2.3", v.WrapperVersion);
        Assert.Equal("7.6.1", v.NativeSdkVersion);
        Assert.Equal("760100", v.NativeSdkBuild);
    }

    [Fact]
    public void WithoutANativeSdkTheNativeVersionIsUnknownAndTheBuildIsNull()
    {
        var rig = Rig.Android();
        rig.Native.IsAvailable = false;
        Assert.Equal("unknown", rig.Controller.Version.NativeSdkVersion);
        Assert.Null(rig.Controller.Version.NativeSdkBuild);
        Assert.Equal("1.2.3", rig.Controller.Version.WrapperVersion);
    }

    [Fact]
    public void ABlankNativeVersionIsUnknown()
    {
        var rig = Rig.Ios();
        rig.Native.NativeSdkVersion = "  ";
        rig.Native.NativeSdkBuild = null;
        Assert.Equal("unknown", rig.Controller.Version.NativeSdkVersion);
        Assert.Null(rig.Controller.Version.NativeSdkBuild);
    }
}
