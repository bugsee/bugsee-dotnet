using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using BugseePlugin.Internal.Crash;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Options;
using BugseePlugin.Internal.Safety;
using BugseePlugin.Tests.Facade.LifecycleArea;
using Xunit;

namespace BugseePlugin.Tests.Crash;

/// <summary>P7 request 1 and 2: the launch path resolves the gate, uses its mask and installs it after the native launch.</summary>
public class CrashGateLaunchWiringTests
{
    private const CrashSignals Widened = CrashSignals.Abrt | CrashSignals.Ill | CrashSignals.Trap | CrashSignals.Segv | CrashSignals.Bus;

    private static CrashGateResolver Verified(FakeCrashGateNative native, Architecture arch = Architecture.Arm64) =>
        (strategy, explicitMask) => CrashGateHook.Resolve(
            new CrashGateInputs(strategy, CrashGatePlatform.Android, CrashRuntime.Mono, new Version(8, 0, 0), 33, arch,
                CrashSignals.None, false),
            explicitMask, deviceVerified: true, native);

    [Fact]
    public void AnActiveGateWidensTheDefaultMaskWithSegvAndBus()
    {
        var native = new FakeCrashGateNative { SnapshotResult = (int)(CrashSignals.Segv | CrashSignals.Bus) };
        var plan = LaunchOptionsTranslator.Translate(NativePlatform.Android,
            new AndroidLaunchOptions { CrashHandlerStrategy = BugseeCrashHandlerStrategy.Auto }, true, Architecture.X64, Verified(native, Architecture.X64));
        Assert.True(plan.CrashSignals!.Value.HasFlag(CrashSignals.Segv | CrashSignals.Bus | CrashSignals.Fpe));
        Assert.Equal(CrashSignalMask.ToOptionValue(plan.CrashSignals.Value), plan.Options[OptionKeys.CaptureCrashSignals.Key]);
        Assert.NotNull(plan.CrashGate);
        Assert.True(plan.CrashGate!.Plan.Active);
    }

    [Fact]
    public void AnInactiveGateKeepsTheOldDefaultMask()
    {
        var plan = LaunchOptionsTranslator.Translate(NativePlatform.Android,
            new AndroidLaunchOptions { CrashHandlerStrategy = BugseeCrashHandlerStrategy.Auto }, true, Architecture.Arm64);
        Assert.Equal(CrashSignalMask.DefaultForDotNet(Architecture.Arm64), plan.CrashSignals);
        Assert.False(plan.CrashSignals!.Value.HasFlag(CrashSignals.Segv));
    }

    [Fact]
    public void DefaultOptionsNeverWidenWhileTheGateIsNotDeviceVerified()
    {
        Assert.False(CrashGateEvidence.DeviceVerified);
        var plan = LaunchOptionsTranslator.Translate(NativePlatform.Android, null, true, Architecture.X64);
        Assert.Equal(CrashSignalMask.DefaultForDotNet(Architecture.X64), plan.CrashSignals);
    }

    [Fact]
    public void AnExplicitMaskWinsAndIsPassedToTheResolver()
    {
        CrashSignals? seen = CrashSignals.All;
        CrashGateResolver spy = (s, m) =>
        {
            seen = m;
            return Verified(new FakeCrashGateNative { SnapshotResult = 3 })(s, m);
        };
        var plan = LaunchOptionsTranslator.Translate(NativePlatform.Android,
            new AndroidLaunchOptions { CrashSignals = BugseeCrashSignals.Abrt, CrashHandlerStrategy = BugseeCrashHandlerStrategy.Auto }, true, Architecture.Arm64, spy);
        Assert.Equal(CrashSignals.Abrt, seen);
        Assert.Equal(CrashSignals.Abrt, plan.CrashSignals);
    }

    [Fact]
    public void AResolverThatThrowsLeavesTheOldDefault()
    {
        CrashGateResolver boom = (_, _) => throw new InvalidOperationException("x");
        var plan = LaunchOptionsTranslator.Translate(NativePlatform.Android, null, true, Architecture.Arm64, boom);
        Assert.True(plan.Ok);
        Assert.Equal(CrashSignalMask.DefaultForDotNet(Architecture.Arm64), plan.CrashSignals);
        Assert.Null(plan.CrashGate);
    }

    [Fact]
    public void IosNeverGetsAGate()
    {
        var plan = LaunchOptionsTranslator.Translate(NativePlatform.Ios,
            new IOSLaunchOptions { CrashHandlerStrategy = BugseeCrashHandlerStrategy.Auto }, true, Architecture.Arm64);
        Assert.Null(plan.CrashGate);
        Assert.Equal(CrashSignalMask.DefaultForDotNet(Architecture.Arm64), plan.CrashSignals);
    }

    [Fact]
    public async Task TheGateIsInstalledImmediatelyAfterTheNativeLaunchReturned()
    {
        var native = new FakeCrashGateNative { SnapshotResult = (int)(CrashSignals.Segv | CrashSignals.Bus) };
        var rig = Rig.Android();
        rig.Controller.CrashGateResolver = Verified(native);
        rig.Native.OnLaunchCalled = () => native.Calls.Add("native-launch");
        await rig.LaunchOkAsync("T", new AndroidLaunchOptions { CrashHandlerStrategy = BugseeCrashHandlerStrategy.Auto });
        Assert.Equal(new[] { "snapshot", "native-launch", "install" }, native.Calls);
        Assert.True(rig.Native.LastLaunch!.Plan.CrashSignals!.Value.HasFlag(CrashSignals.Segv));
    }

    [Fact]
    public async Task AFailedLaunchDoesNotInstallTheGate()
    {
        var native = new FakeCrashGateNative { SnapshotResult = 3 };
        var rig = Rig.Android();
        rig.Controller.CrashGateResolver = Verified(native);
        rig.Native.Launch = LaunchMode.Throw;
        await rig.Controller.LaunchAsync("T", new AndroidLaunchOptions { CrashHandlerStrategy = BugseeCrashHandlerStrategy.Auto });
        Assert.DoesNotContain("install", native.Calls);
    }

    [Fact]
    public async Task AnExplicitMaskKeepsTheGateInertWhileTheGateIsNotDeviceVerified()
    {
        var native = new FakeCrashGateNative { SnapshotResult = (int)(CrashSignals.Segv | CrashSignals.Bus) };
        CrashGateResolver unverified = (strategy, explicitMask) => CrashGateHook.Resolve(
            new CrashGateInputs(strategy, CrashGatePlatform.Android, CrashRuntime.Mono, new Version(8, 0, 0), 33, Architecture.Arm64,
                CrashSignals.None, false),
            explicitMask, deviceVerified: false, native);
        var options = new AndroidLaunchOptions
        {
            CrashSignals = BugseeCrashSignals.Abrt | BugseeCrashSignals.Segv,
            CrashHandlerStrategy = BugseeCrashHandlerStrategy.Auto,
        };
        var plan = LaunchOptionsTranslator.Translate(NativePlatform.Android, options, true, Architecture.Arm64, unverified);
        Assert.Equal(CrashSignals.Abrt | CrashSignals.Segv, plan.CrashSignals);
        Assert.False(plan.CrashGate?.Plan.Active ?? false);
        var rig = Rig.Android();
        rig.Controller.CrashGateResolver = unverified;
        await rig.LaunchOkAsync("T", options);
        Assert.Empty(native.Calls);
    }
}
