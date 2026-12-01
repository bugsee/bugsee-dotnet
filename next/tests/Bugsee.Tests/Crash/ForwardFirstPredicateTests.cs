using System.Runtime.InteropServices;
using BugseePlugin.Internal.Crash;
using BugseePlugin.Internal.Options;
using Xunit;

namespace BugseePlugin.Tests.Crash;

public class ForwardFirstPredicateTests
{
    private const ulong Limit = ForwardFirstPredicate.DefaultNullAreaLimit;
    private const ulong Ip = 0x7000_1234;

    [Theory]
    [InlineData((int)(CrashSignals.Segv), 0UL)]
    [InlineData((int)(CrashSignals.Segv), 8UL)]
    [InlineData((int)(CrashSignals.Segv), Limit - 1)]
    [InlineData((int)(CrashSignals.Bus), 0UL)]
    [InlineData((int)(CrashSignals.Bus), 0x20UL)]
    public void ANullAreaAccessCouldBeAManagedNullReference(int signalBits, ulong address)
    {
        Assert.True(ForwardFirstPredicate.MayRecover((CrashSignals)signalBits, 1, address, Ip, Limit, Architecture.Arm64));
    }

    [Theory]
    [InlineData((int)(CrashSignals.Segv), Limit)]
    [InlineData((int)(CrashSignals.Segv), 0x7fff_0000_1000UL)]
    [InlineData((int)(CrashSignals.Bus), Limit)]
    public void AnAccessOutsideTheNullAreaIsANativeCrashAndGoesStraightToTheSdk(int signalBits, ulong address)
    {
        Assert.False(ForwardFirstPredicate.MayRecover((CrashSignals)signalBits, 1, address, Ip, Limit, Architecture.Arm64));
    }

    [Fact]
    public void AJumpToTheFaultingAddressIsNotANullRead()
    {
        Assert.False(ForwardFirstPredicate.MayRecover(CrashSignals.Segv, 1, 0, 0, Limit, Architecture.X64));
        Assert.False(ForwardFirstPredicate.MayRecover(CrashSignals.Segv, 1, 0x40, 0x40, Limit, Architecture.X64));
    }

    [Theory]
    [InlineData(ForwardFirstPredicate.FpeIntDiv)]
    [InlineData(ForwardFirstPredicate.FpeIntOvf)]
    public void IntegerDivisionFaultsOnX86AreForwardedFirst(int code)
    {
        Assert.True(ForwardFirstPredicate.MayRecover(CrashSignals.Fpe, code, 0, Ip, Limit, Architecture.X64));
        Assert.True(ForwardFirstPredicate.MayRecover(CrashSignals.Fpe, code, 0, Ip, Limit, Architecture.X86));
    }

    [Theory]
    [InlineData(0)]   // SI_USER: a raise(SIGFPE) from native code
    [InlineData(3)]   // FPE_FLTDIV
    public void OtherSigfpeCodesAreNotManagedExceptions(int code)
    {
        Assert.False(ForwardFirstPredicate.MayRecover(CrashSignals.Fpe, code, 0, Ip, Limit, Architecture.X64));
    }

    [Theory]
    [InlineData(Architecture.Arm64)]
    [InlineData(Architecture.Arm)]
    public void OnArmTheJitChecksTheDivisorItselfSoSigfpeIsNeverTheRuntimes(Architecture arch)
    {
        Assert.False(ForwardFirstPredicate.MayRecover(CrashSignals.Fpe, ForwardFirstPredicate.FpeIntDiv, 0, Ip, Limit, arch));
    }

    [Theory]
    [InlineData((int)(CrashSignals.Abrt))]
    [InlineData((int)(CrashSignals.Ill))]
    [InlineData((int)(CrashSignals.Trap))]
    [InlineData((int)(CrashSignals.Segv | CrashSignals.Bus))]
    [InlineData((int)(CrashSignals.None))]
    public void AbrtIllTrapAndNonSingleSignalsAreNeverChainedFirst(int signalBits)
    {
        Assert.False(ForwardFirstPredicate.MayRecover((CrashSignals)signalBits, 1, 0, Ip, Limit, Architecture.X64));
    }
}
