using System;
using BugseePlugin.Internal.Crash;
using BugseePlugin.Internal.Options;
using Xunit;

namespace BugseePlugin.Tests.Crash;

public class CrashGateControllerTests
{
    private const CrashSignals SegvBus = CrashSignals.Segv | CrashSignals.Bus;

    private static CrashGatePlan Active(CrashSignals gated = SegvBus, CrashGateBlockMode block = CrashGateBlockMode.RawSyscall) =>
        new(true, CrashGateReason.Active, gated, block, ForwardFirstPredicate.DefaultNullAreaLimit);

    private static CrashGatePlan Off() => new(false, CrashGateReason.StrategyDefault, CrashSignals.None, CrashGateBlockMode.None, 0);

    [Fact]
    public void AnInactivePlanTouchesNothingNative()
    {
        var fake = new FakeCrashGateNative();
        var c = new CrashGateController(Off(), fake);
        Assert.False(c.BeforeLaunch());
        Assert.False(c.AfterLaunch());
        Assert.Empty(fake.Calls);
        Assert.Equal(CrashGateOutcome.NotActive, c.Outcome);
        Assert.Equal(CrashSignals.None, c.Installed);
    }

    [Fact]
    public void TheSnapshotComesBeforeTheInstallAndOnlySignalsWithARuntimeHandlerAreGated()
    {
        var fake = new FakeCrashGateNative { SnapshotResult = (int)CrashSignals.Segv };
        var c = new CrashGateController(Active(), fake);
        Assert.True(c.BeforeLaunch());
        Assert.True(c.AfterLaunch());
        Assert.Equal(new[] { "snapshot", "install" }, fake.Calls);
        Assert.Equal((int)CrashSignals.Segv, fake.LastSignals);
        Assert.Equal((int)CrashGateBlockMode.RawSyscall, fake.LastBlockMode);
        Assert.Equal(ForwardFirstPredicate.DefaultNullAreaLimit, fake.LastLimit);
        Assert.Equal(CrashGateOutcome.Installed, c.Outcome);
        Assert.Equal(CrashSignals.Segv, c.Installed);
    }

    [Fact]
    public void WithoutASnapshotNothingIsInstalled()
    {
        var fake = new FakeCrashGateNative { SnapshotResult = (int)SegvBus };
        var c = new CrashGateController(Active(), fake);
        Assert.False(c.AfterLaunch());
        Assert.Empty(fake.Calls);
        Assert.Equal(CrashGateOutcome.NotSnapshotted, c.Outcome);
    }

    [Fact]
    public void ASnapshotWithNoUsableRuntimeHandlerLeavesNothingToGate()
    {
        var fake = new FakeCrashGateNative { SnapshotResult = 0 };
        var c = new CrashGateController(Active(), fake);
        Assert.False(c.BeforeLaunch());
        Assert.False(c.AfterLaunch());
        Assert.Equal(new[] { "snapshot" }, fake.Calls);
        Assert.Equal(CrashGateOutcome.NothingToGate, c.Outcome);
    }

    [Fact]
    public void TheSnapshotIsTakenOnceBecauseASecondOneAfterLaunchWouldRecordTheSdkAsTheRuntime()
    {
        var fake = new FakeCrashGateNative { SnapshotResult = (int)SegvBus };
        var c = new CrashGateController(Active(), fake);
        c.BeforeLaunch();
        c.AfterLaunch();
        c.BeforeLaunch();
        Assert.Equal(new[] { "snapshot", "install" }, fake.Calls);
    }

    [Fact]
    public void InstallingTwiceInstallsOnce()
    {
        var fake = new FakeCrashGateNative { SnapshotResult = (int)SegvBus };
        var c = new CrashGateController(Active(), fake);
        c.BeforeLaunch();
        c.AfterLaunch();
        Assert.False(c.AfterLaunch());
        Assert.Equal(new[] { "snapshot", "install" }, fake.Calls);
    }

    [Fact]
    public void AnInstallThatInstalledNothingIsNotReportedAsInstalled()
    {
        var fake = new FakeCrashGateNative { SnapshotResult = (int)SegvBus, InstallResult = 0 };
        var c = new CrashGateController(Active(), fake);
        c.BeforeLaunch();
        Assert.False(c.AfterLaunch());
        Assert.Equal(CrashGateOutcome.NothingToGate, c.Outcome);
        Assert.Equal(CrashSignals.None, c.Installed);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void NativeFailuresNeverEscape(int which)
    {
        Exception ex = which switch
        {
            0 => new DllNotFoundException("native text that must not be kept"),
            1 => new EntryPointNotFoundException("native text"),
            _ => new InvalidOperationException("native text"),
        };
        var fake = new FakeCrashGateNative { SnapshotResult = (int)SegvBus, Throw = ex };
        var c = new CrashGateController(Active(), fake);
        var before = Record.Exception(() => c.BeforeLaunch());
        var after = Record.Exception(() => c.AfterLaunch());
        var un = Record.Exception(() => c.Uninstall());
        Assert.Null(before);
        Assert.Null(after);
        Assert.Null(un);
        Assert.Equal(CrashGateOutcome.NativeUnavailable, c.Outcome);
        Assert.Equal(CrashSignals.None, c.Installed);
    }

    [Fact]
    public void AnInstallFailureAfterAGoodSnapshotIsNativeUnavailable()
    {
        var fake = new FakeCrashGateNative { SnapshotResult = (int)SegvBus };
        var c = new CrashGateController(Active(), fake);
        c.BeforeLaunch();
        fake.Throw = new EntryPointNotFoundException();
        Assert.False(c.AfterLaunch());
        Assert.Equal(CrashGateOutcome.NativeUnavailable, c.Outcome);
    }

    [Fact]
    public void UninstallOnlyCallsNativeAfterAnInstall()
    {
        var fake = new FakeCrashGateNative { SnapshotResult = (int)SegvBus };
        var c = new CrashGateController(Active(), fake);
        c.Uninstall();
        Assert.Empty(fake.Calls);
        c.BeforeLaunch();
        c.AfterLaunch();
        c.Uninstall();
        Assert.Equal("uninstall", fake.Calls[^1]);
        Assert.Equal(CrashSignals.None, c.Installed);
    }

    [Fact]
    public void TheRealInteropWithoutThePackagedLibraryIsAQuietNativeUnavailable()
    {
        var c = CrashGateController.Create(Active());
        Assert.False(c.BeforeLaunch());
        Assert.False(c.AfterLaunch());
        Assert.Equal(CrashGateOutcome.NativeUnavailable, c.Outcome);
    }
}
