using System.Runtime.InteropServices;
using BugseePlugin.Internal.Options;
using Xunit;

namespace BugseePlugin.Tests.Options;

public class CrashSignalDefaultTests
{
    [Theory]
    [InlineData(Architecture.Arm64)]
    [InlineData(Architecture.Arm)]
    public void OnArmTheRuntimeSignalsAreLeftOutButDivideByZeroStaysIn(Architecture arch)
    {
        var mask = CrashSignalMask.DefaultForDotNet(arch);
        Assert.Equal(CrashSignals.Abrt | CrashSignals.Ill | CrashSignals.Trap | CrashSignals.Fpe, mask);
    }

    [Theory]
    [InlineData(Architecture.X64)]
    [InlineData(Architecture.X86)]
    public void OnX86TheRuntimeAlsoUsesSigfpeSoItIsLeftOut(Architecture arch)
    {
        var mask = CrashSignalMask.DefaultForDotNet(arch);
        Assert.Equal(CrashSignals.Abrt | CrashSignals.Ill | CrashSignals.Trap, mask);
    }

    [Theory]
    [InlineData(Architecture.Arm64)]
    [InlineData(Architecture.X64)]
    public void SegvAndBusAreNeverInTheDefaultBecauseTheRuntimeTurnsThemIntoNullReferenceException(Architecture arch)
    {
        var mask = CrashSignalMask.DefaultForDotNet(arch);
        Assert.Equal(CrashSignals.None, mask & (CrashSignals.Segv | CrashSignals.Bus));
    }

    [Theory]
    [InlineData(Architecture.Arm64)]
    [InlineData(Architecture.X64)]
    public void TheDefaultIsAValidOptionValueAndNeverTheSdkSentinel(Architecture arch)
    {
        var mask = CrashSignalMask.DefaultForDotNet(arch);
        Assert.Equal(CrashSignals.None, mask & CrashSignals.Default);
        Assert.Equal((int)mask, CrashSignalMask.ToOptionValue(mask));
    }
}
