using System;
using System.Linq;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Lifecycle;
using BugseePlugin.Internal.Lifecycle;
using Xunit;

namespace BugseePlugin.Tests.Facade.LifecycleArea;

/// <summary>
/// Facade plan A14 and the hold pairing: with the Android startup hold ON, every display is black until the managed side
/// releases it, so launch must call the release on EVERY path, failures included. These tests are what makes turning the
/// manifest entry on safe (see HoldPairingTests for the manifest half).
/// </summary>
public class StartupHoldTests
{
    public static TheoryData<string> Outcomes() => new()
    {
        "Accepted", "Deferred", "Refused", "NativeThrows", "NativeStartThrows", "InvalidToken", "InvalidEndpoint", "AlreadyRunning", "StopInProgress", "DeadlinePasses",
    };

    private static async Task<LaunchResult> Run(Rig rig, string outcome)
    {
        var android = new AndroidLaunchOptions();
        switch (outcome)
        {
            case "Accepted":
                return await rig.LaunchOkAsync();
            case "Deferred":
                rig.Native.EventsOnLaunch = Array.Empty<string>();
                return await rig.Controller.LaunchAsync("TOKEN", android);
            case "Refused":
                rig.Native.Launch = LaunchMode.Refuse;
                return await rig.Controller.LaunchAsync("TOKEN", android);
            case "NativeThrows":
                rig.Native.Launch = LaunchMode.Throw;
                return await rig.Controller.LaunchAsync("TOKEN", android);
            case "NativeStartThrows":
                rig.Native.ThrowOnStart = true;
                return await rig.Controller.LaunchAsync("TOKEN", android);
            case "InvalidToken":
                return await rig.Controller.LaunchAsync(" ", android);
            case "InvalidEndpoint":
                return await rig.Controller.LaunchAsync("TOKEN", new AndroidLaunchOptions { Endpoint = "not a url" });
            case "AlreadyRunning":
                rig.Native.SeedStatus = SdkStatus.Launched;
                return await rig.Controller.LaunchAsync("TOKEN", android);
            case "StopInProgress":
                rig.Controller.AddStatusChanged((_, _) => { });
                rig.Native.Emit("Stopping");
                return await rig.Controller.LaunchAsync("TOKEN", android);
            case "DeadlinePasses":
                rig.Native.Launch = LaunchMode.Pending;
                rig.Native.EventsOnLaunch = Array.Empty<string>();
                var pending = rig.Controller.LaunchAsync("TOKEN", android);
                rig.Time.Advance(LifecycleTimings.Launch);
                Assert.True(pending.IsCompleted, "the deadline did not complete the launch");
                return await pending;
            default:
                throw new InvalidOperationException();
        }
    }

    [Theory]
    [MemberData(nameof(Outcomes))]
    public async Task OnAndroidEveryLaunchPathReleasesTheHoldExactlyOnce(string outcome)
    {
        var rig = Rig.Android();
        await Run(rig, outcome);
        Assert.Equal(1, rig.Native.ReleaseCount);
    }

    [Theory]
    [MemberData(nameof(Outcomes))]
    public async Task OnIosTheHoldIsNeverTouched(string outcome)
    {
        var rig = Rig.Ios();
        await Run(rig, outcome);
        Assert.Equal(0, rig.Native.ReleaseCount);
    }

    [Fact]
    public async Task WithoutANativeSdkThereIsNothingToRelease()
    {
        var rig = Rig.Android();
        rig.Native.IsAvailable = false;
        await rig.Controller.LaunchAsync("TOKEN", null);
        Assert.Equal(0, rig.Native.ReleaseCount);
    }

    [Fact]
    public async Task TheDefaultReleasesAfterTheNativeLaunchCallWasMade()
    {
        var rig = Rig.Android();
        await rig.Controller.LaunchAsync("TOKEN", new AndroidLaunchOptions());
        var calls = rig.Native.Calls;
        Assert.True(calls.IndexOf("Launch") < calls.IndexOf("Release"), string.Join(",", calls));
    }

    [Fact]
    public async Task TheEarlyOptionReleasesBeforeTheNativeLaunchCallAndStillOnlyOnce()
    {
        var rig = Rig.Android();
        await rig.LaunchOkAsync("TOKEN", new AndroidLaunchOptions { StartupHoldRelease = BugseeStartupHoldRelease.Early });
        var calls = rig.Native.Calls;
        Assert.True(calls.IndexOf("Release") < calls.IndexOf("Launch"), string.Join(",", calls));
        Assert.Equal(1, rig.Native.ReleaseCount);
    }

    [Fact]
    public async Task TheEarlyOptionStillReleasesWhenTheLaunchFails()
    {
        var rig = Rig.Android();
        rig.Native.Launch = LaunchMode.Refuse;
        await rig.Controller.LaunchAsync("TOKEN", new AndroidLaunchOptions { StartupHoldRelease = BugseeStartupHoldRelease.Early });
        Assert.Equal(1, rig.Native.ReleaseCount);
    }

    [Fact]
    public async Task ASecondLaunchDoesNotReleaseAgainOnceTheReleaseSucceeded()
    {
        var rig = Rig.Android();
        await rig.LaunchOkAsync();
        await rig.Controller.StopAsync();
        await rig.LaunchOkAsync();
        Assert.Equal(1, rig.Native.ReleaseCount);
    }

    [Fact]
    public async Task AReleaseThatReportsItCouldNotBeDoneIsRetriedByTheNextLaunch()
    {
        var rig = Rig.Android();
        rig.Native.ReleaseResult = false;
        await rig.Controller.LaunchAsync("TOKEN", null);
        var first = rig.Native.ReleaseCount;
        Assert.True(first >= 1);
        rig.Native.ReleaseResult = true;
        await rig.Controller.StopAsync();
        await rig.LaunchOkAsync();
        Assert.True(rig.Native.ReleaseCount > first);
        var settled = rig.Native.ReleaseCount;
        await rig.Controller.StopAsync();
        await rig.LaunchOkAsync();
        Assert.Equal(settled, rig.Native.ReleaseCount);
    }

    [Fact]
    public async Task AThrowingReleaseNeverChangesTheLaunchResultAndHasNoMessageInTheWarning()
    {
        using var log = FacadeDiagnostics.Capture();
        var rig = Rig.Android();
        rig.Native.ThrowOnRelease = true;
        Assert.Equal(LaunchResult.Launched, await rig.Controller.LaunchAsync("TOKEN", null));
        Assert.DoesNotContain(log.Messages, m => m.Contains(FakeNativeLifecycle.Secret));
    }

    [Fact]
    public void ALaunchedEventReleasesTheHoldEvenWhenNobodyCalledLaunch()
    {
        var rig = Rig.Android();
        rig.Controller.AddStatusChanged((_, _) => { });
        rig.Native.Emit("Launched");
        rig.Native.Emit("Launched");
        Assert.Equal(1, rig.Native.ReleaseCount);
    }

    [Fact]
    public async Task RelaunchPathsReleaseToo()
    {
        var rig = Rig.Android();
        rig.Native.Launch = LaunchMode.Refuse;
        await rig.Controller.LaunchAsync("TOKEN", null);
        Assert.Equal(1, rig.Native.ReleaseCount);
        Assert.Equal(LaunchResult.InvalidToken, await rig.Controller.RelaunchAsync(null));
        Assert.Equal(1, rig.Native.ReleaseCount);
    }
}
