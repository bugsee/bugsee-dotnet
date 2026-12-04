using System;
using System.Runtime.InteropServices;
using BugseePlugin.Internal.Crash;
using BugseePlugin.Internal.Options;
using Xunit;

namespace BugseePlugin.Tests.Crash;

public class CrashGateMaskPolicyTests
{
    private const CrashSignals Base = CrashSignals.Abrt | CrashSignals.Ill | CrashSignals.Trap;
    private const CrashSignals Full = CrashSignals.Abrt | CrashSignals.Ill | CrashSignals.Trap | CrashSignals.Segv | CrashSignals.Bus | CrashSignals.Fpe;

    private static CrashGatePlan ActivePlan() =>
        new(true, CrashGateReason.Active, CrashSignals.Segv | CrashSignals.Bus, CrashGateBlockMode.RawSyscall, ForwardFirstPredicate.DefaultNullAreaLimit);

    private static CrashGatePlan OffPlan() =>
        new(false, CrashGateReason.StrategyDefault, CrashSignals.None, CrashGateBlockMode.None, 0);

    [Fact]
    public void WithoutAnActiveGateTheDefaultIsTheExistingProposal()
    {
        Assert.Equal(Base, CrashGateMaskPolicy.DefaultMask(OffPlan(), Architecture.X64, true));
        Assert.Equal(Base | CrashSignals.Fpe, CrashGateMaskPolicy.DefaultMask(OffPlan(), Architecture.Arm64, true));
    }

    [Fact]
    public void AnActiveGateThatIsNotDeviceVerifiedChangesNothing()
    {
        Assert.Equal(Base, CrashGateMaskPolicy.DefaultMask(ActivePlan(), Architecture.X64, false));
        Assert.Equal(Base | CrashSignals.Fpe, CrashGateMaskPolicy.DefaultMask(ActivePlan(), Architecture.Arm64, false));
    }

    [Theory]
    [InlineData(Architecture.X64)]
    [InlineData(Architecture.X86)]
    [InlineData(Architecture.Arm64)]
    [InlineData(Architecture.Arm)]
    public void AnActiveVerifiedGateAddsSegvAndBusEverywhereAndSigfpeOnX86(Architecture arch)
    {
        Assert.Equal(Full, CrashGateMaskPolicy.DefaultMask(ActivePlan(), arch, true));
    }

    [Fact]
    public void TheDefaultIsAValidOptionValueAndNeverCarriesTheSdkSentinel()
    {
        var mask = CrashGateMaskPolicy.DefaultMask(ActivePlan(), Architecture.X64, true);
        Assert.Equal((int)mask, CrashSignalMask.ToOptionValue(mask));
        Assert.Equal(CrashSignals.None, mask & CrashSignals.Default);
    }

    [Fact]
    public void NothingHasBeenVerifiedOnADeviceYetSoTheShippedDefaultIsUnchanged()
    {
        Assert.False(CrashGateEvidence.DeviceVerified);
        Assert.False(CrashGateEvidence.AppleGateEnabled);
    }

    private static CrashGateInputs Inputs(int strategy = CrashGateStrategy.Auto, int api = 33, Architecture arch = Architecture.Arm64, string version = "8.0.11") =>
        new(strategy, CrashGatePlatform.Android, CrashRuntime.Mono, Version.Parse(version), api, arch, CrashSignals.None, false);

    [Fact]
    public void AnExplicitMaskPassesThroughUnchangedAndDrivesTheGateOnceDeviceVerified()
    {
        var r = CrashGateHook.Resolve(Inputs(arch: Architecture.X64), Full, true, Covered());
        Assert.Equal(Full, r.EffectiveMask);
        Assert.True(r.Plan.Active);
        Assert.Equal(CrashSignals.Segv | CrashSignals.Bus | CrashSignals.Fpe, r.Plan.GatedSignals);
    }

    [Fact]
    public void ASdkSentinelMaskIsPassedThroughAndGatesNothing()
    {
        var r = CrashGateHook.Resolve(Inputs(), CrashSignals.Default, true, Covered());
        Assert.Equal(CrashSignals.Default, r.EffectiveMask);
        Assert.False(r.Plan.Active);
        Assert.Equal(CrashGateReason.NoGatedSignals, r.Plan.Reason);
    }

    [Fact]
    public void WithoutAnExplicitMaskAndWithoutDeviceEvidenceTheMaskStaysTheOldDefaultAndTheGateHasNothingToDo()
    {
        var r = CrashGateHook.Resolve(Inputs(arch: Architecture.X64), null, false, Covered());
        Assert.Equal(Base, r.EffectiveMask);
        Assert.False(r.Plan.Active);
        Assert.Equal(CrashGateReason.NoGatedSignals, r.Plan.Reason);
    }

    [Fact]
    public void WithoutAnExplicitMaskButWithEvidenceAnActiveGateGetsTheFullMask()
    {
        var r = CrashGateHook.Resolve(Inputs(arch: Architecture.X64), null, true, Covered());
        Assert.Equal(Full, r.EffectiveMask);
        Assert.True(r.Plan.Active);
    }

    [Fact]
    public void AnInactiveStrategyKeepsTheOldDefaultEvenWithEvidence()
    {
        var r = CrashGateHook.Resolve(Inputs(strategy: CrashGateStrategy.Default, arch: Architecture.X64), null, true, Covered());
        Assert.Equal(Base, r.EffectiveMask);
        Assert.False(r.Plan.Active);
        Assert.Equal(CrashGateReason.StrategyDefault, r.Plan.Reason);
    }

    [Fact]
    public void AnUnsupportedApiLevelKeepsTheOldDefaultEvenWithEvidence()
    {
        var r = CrashGateHook.Resolve(Inputs(api: 24, arch: Architecture.X64), null, true, Covered());
        Assert.Equal(Base, r.EffectiveMask);
        Assert.Equal(CrashGateReason.ApiLevelTooLow, r.Plan.Reason);
    }

    private static FakeCrashGateNative Covered() => new() { SnapshotResult = (int)(CrashSignals.Segv | CrashSignals.Bus | CrashSignals.Fpe) };

    [Fact]
    public void ASnapshotThatCoversTheGatedSignalsWidensTheMaskAndHandsTheSameControllerToTheLaunch()
    {
        var native = Covered();
        var r = CrashGateHook.Resolve(Inputs(arch: Architecture.X64), null, true, native);
        Assert.Equal(Full, r.EffectiveMask);
        Assert.True(r.Plan.Active);
        Assert.Equal(new[] { "snapshot" }, native.Calls);
        Assert.NotNull(r.Controller);
        Assert.False(r.Controller!.BeforeLaunch(), "the snapshot is taken once, by Resolve");
        Assert.Equal(new[] { "snapshot" }, native.Calls);
        Assert.True(r.Controller.AfterLaunch());
        Assert.Equal(new[] { "snapshot", "install" }, native.Calls);
    }

    [Fact]
    public void ANativeUnavailableSnapshotKeepsTheOldMaskEvenWithEvidence()
    {
        var native = new FakeCrashGateNative { Throw = new DllNotFoundException() };
        var r = CrashGateHook.Resolve(Inputs(arch: Architecture.X64), null, true, native);
        Assert.Equal(Base, r.EffectiveMask);
        Assert.Equal(CrashGateOutcome.NativeUnavailable, r.Controller!.Outcome);
        Assert.False(r.Controller.AfterLaunch());
        Assert.DoesNotContain("install", native.Calls);
    }

    [Fact]
    public void ANothingToGateSnapshotKeepsTheOldMaskEvenWithEvidence()
    {
        var native = new FakeCrashGateNative { SnapshotResult = 0 };
        var r = CrashGateHook.Resolve(Inputs(arch: Architecture.Arm64), null, true, native);
        Assert.Equal(Base | CrashSignals.Fpe, r.EffectiveMask);
        Assert.Equal(CrashGateOutcome.NothingToGate, r.Controller!.Outcome);
        Assert.DoesNotContain("install", native.Calls);
    }

    [Fact]
    public void WithoutEvidenceOrAnActivePlanTheNativeLibraryIsNotTouchedWhileResolving()
    {
        var native = Covered();
        CrashGateHook.Resolve(Inputs(arch: Architecture.X64), null, false, native);
        CrashGateHook.Resolve(Inputs(strategy: CrashGateStrategy.Default, arch: Architecture.X64), null, true, native);
        Assert.Empty(native.Calls);
    }

    [Fact]
    public void TheProcessFormNeverThrowsAndOnTheHostIsOffBecauseTheRuntimeIsNotMono()
    {
        var r = CrashGateHook.Resolve(CrashGateStrategy.Auto, CrashGatePlatform.Android, 33, null);
        Assert.False(r.Plan.Active);
        Assert.Equal(CrashGateReason.RuntimeNotSupported, r.Plan.Reason);
        Assert.Equal(CrashSignalMask.DefaultForDotNet(), r.EffectiveMask);
    }
}
