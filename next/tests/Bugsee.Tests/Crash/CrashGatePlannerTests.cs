using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using BugseePlugin.Internal.Crash;
using BugseePlugin.Internal.Options;
using Xunit;

namespace BugseePlugin.Tests.Crash;

public class CrashGatePlannerTests
{
    private const CrashSignals All = CrashSignals.Abrt | CrashSignals.Segv | CrashSignals.Bus | CrashSignals.Ill | CrashSignals.Fpe | CrashSignals.Trap;

    private static CrashGateInputs Good(
        int strategy = CrashGateStrategy.ChainAtStart,
        CrashGatePlatform platform = CrashGatePlatform.Android,
        CrashRuntime runtime = CrashRuntime.Mono,
        string version = "8.0.11",
        int api = 33,
        Architecture arch = Architecture.Arm64,
        CrashSignals mask = All,
        bool apple = false) =>
        new(strategy, platform, runtime, Version.Parse(version), api, arch, mask, apple);

    [Fact]
    public void TheSupportedCombinationIsActiveOnAndroidMonoWithRawSyscallBlocking()
    {
        var plan = CrashGatePlanner.Plan(Good());
        Assert.True(plan.Active);
        Assert.Equal(CrashGateReason.Active, plan.Reason);
        Assert.Equal(CrashGateBlockMode.RawSyscall, plan.BlockMode);
        Assert.Equal(ForwardFirstPredicate.DefaultNullAreaLimit, plan.NullAreaLimit);
    }

    [Theory]
    [InlineData(CrashGateStrategy.ChainAtStart)]
    [InlineData(CrashGateStrategy.Auto)]
    public void ChainAtStartAndAutoBehaveTheSame(int strategy)
    {
        Assert.True(CrashGatePlanner.Plan(Good(strategy: strategy)).Active);
    }

    [Fact]
    public void TheDefaultStrategyKeepsTheOldOrderWhateverElseIsTrue()
    {
        var plan = CrashGatePlanner.Plan(Good(strategy: CrashGateStrategy.Default));
        Assert.False(plan.Active);
        Assert.Equal(CrashGateReason.StrategyDefault, plan.Reason);
    }

    [Fact]
    public void PreloadIsRefusedBecauseTheNativeSdkWouldHaveToChange()
    {
        var plan = CrashGatePlanner.Plan(Good(strategy: CrashGateStrategy.Preload, runtime: CrashRuntime.Unknown));
        Assert.False(plan.Active);
        Assert.Equal(CrashGateReason.PreloadUnsupported, plan.Reason);
    }

    [Fact]
    public void AnUnknownStrategyNumberIsOff()
    {
        var plan = CrashGatePlanner.Plan(Good(strategy: 99));
        Assert.False(plan.Active);
        Assert.Equal(CrashGateReason.StrategyDefault, plan.Reason);
    }

    [Fact]
    public void AnotherPlatformIsOff()
    {
        var plan = CrashGatePlanner.Plan(Good(platform: CrashGatePlatform.Other));
        Assert.Equal(CrashGateReason.UnsupportedPlatform, plan.Reason);
        Assert.False(plan.Active);
    }

    [Fact]
    public void AnUnknownRuntimeIsOff()
    {
        var plan = CrashGatePlanner.Plan(Good(runtime: CrashRuntime.Unknown));
        Assert.Equal(CrashGateReason.UnknownRuntime, plan.Reason);
        Assert.False(plan.Active);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void CoreClrAndNativeAotAreOffUntilVerified(int runtime)
    {
        var plan = CrashGatePlanner.Plan(Good(runtime: (CrashRuntime)runtime));
        Assert.Equal(CrashGateReason.RuntimeNotSupported, plan.Reason);
        Assert.False(plan.Active);
    }

    [Theory]
    [InlineData("10.0.0")]
    [InlineData("10.0.1")]
    [InlineData("10.0.3")]
    public void MonoOfDotNet10Before1004IsOffBecauseOfRuntimeIssue123346(string version)
    {
        var plan = CrashGatePlanner.Plan(Good(version: version));
        Assert.Equal(CrashGateReason.RuntimeVersionBroken, plan.Reason);
        Assert.False(plan.Active);
    }

    [Theory]
    [InlineData("8.0.0")]
    [InlineData("9.0.7")]
    [InlineData("9.9.9")]
    [InlineData("10.0.4")]
    [InlineData("10.1.0")]
    public void OtherMonoVersionsAreNotAffected(string version)
    {
        Assert.True(CrashGatePlanner.Plan(Good(version: version)).Active);
    }

    [Fact]
    public void AnUnknownRuntimeVersionIsNotTreatedAsBroken()
    {
        var inputs = Good() with { RuntimeVersion = null };
        Assert.True(CrashGatePlanner.Plan(inputs).Active);
    }

    [Theory]
    [InlineData(21)]
    [InlineData(25)]
    public void AndroidBefore26FallsBackToTheDefaultOrder(int api)
    {
        var plan = CrashGatePlanner.Plan(Good(api: api));
        Assert.Equal(CrashGateReason.ApiLevelTooLow, plan.Reason);
        Assert.False(plan.Active);
    }

    [Fact]
    public void Android26IsTheFirstSupportedLevel()
    {
        Assert.True(CrashGatePlanner.Plan(Good(api: 26)).Active);
    }

    [Fact]
    public void AppleIsOffUntilItsEvidenceFlagIsSet()
    {
        var off = CrashGatePlanner.Plan(Good(platform: CrashGatePlatform.Apple, api: 0));
        Assert.Equal(CrashGateReason.AppleUnverified, off.Reason);
        Assert.False(off.Active);

        var on = CrashGatePlanner.Plan(Good(platform: CrashGatePlatform.Apple, api: 0, apple: true));
        Assert.True(on.Active);
        Assert.Equal(CrashGateBlockMode.None, on.BlockMode);
    }

    [Fact]
    public void AMaskWithoutSegvBusOrFpeHasNothingToGate()
    {
        var plan = CrashGatePlanner.Plan(Good(mask: CrashSignals.Abrt | CrashSignals.Ill | CrashSignals.Trap));
        Assert.Equal(CrashGateReason.NoGatedSignals, plan.Reason);
        Assert.False(plan.Active);
    }

    [Fact]
    public void OnArm64FpeIsNotGatedBecauseTheRuntimeNeverGetsOne()
    {
        var plan = CrashGatePlanner.Plan(Good(arch: Architecture.Arm64));
        Assert.Equal(CrashSignals.Segv | CrashSignals.Bus, plan.GatedSignals);
        Assert.Equal(CrashGateReason.NoGatedSignals, CrashGatePlanner.Plan(Good(arch: Architecture.Arm64, mask: CrashSignals.Fpe)).Reason);
    }

    [Fact]
    public void OnX64FpeIsGatedToo()
    {
        var plan = CrashGatePlanner.Plan(Good(arch: Architecture.X64));
        Assert.Equal(CrashSignals.Segv | CrashSignals.Bus | CrashSignals.Fpe, plan.GatedSignals);
    }

    [Fact]
    public void OnlyTheSignalsTheSdkWasGivenAreGatedAndAbrtIsNeverOne()
    {
        var plan = CrashGatePlanner.Plan(Good(arch: Architecture.X64, mask: CrashSignals.Segv | CrashSignals.Abrt));
        Assert.Equal(CrashSignals.Segv, plan.GatedSignals);
        Assert.Equal(CrashSignals.None, CrashGatePlanner.Plan(Good()).GatedSignals & (CrashSignals.Abrt | CrashSignals.Ill | CrashSignals.Trap));
    }

    [Fact]
    public void AnInactivePlanGatesNothing()
    {
        var plan = CrashGatePlanner.Plan(Good(strategy: CrashGateStrategy.Default));
        Assert.Equal(CrashSignals.None, plan.GatedSignals);
        Assert.Equal(CrashGateBlockMode.None, plan.BlockMode);
    }

    [Fact]
    public void EveryReasonIsDocumented()
    {
        var doc = File.ReadAllText(Path.Combine(RepoPaths.NextRoot, "docs", "facade", "p7-crashgate.md"));
        foreach (var name in Enum.GetNames(typeof(CrashGateReason)))
        {
            Assert.Contains("`" + name + "`", doc);
        }
    }
}
