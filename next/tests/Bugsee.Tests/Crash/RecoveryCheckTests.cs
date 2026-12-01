using BugseePlugin.Internal.Crash;
using Xunit;

namespace BugseePlugin.Tests.Crash;

public class RecoveryCheckTests
{
    [Theory]
    [InlineData(0x1000UL, 0x7000UL, 0x2000UL, 0x7000UL)]
    [InlineData(0x1000UL, 0x7000UL, 0x1000UL, 0x6000UL)]
    [InlineData(0x1000UL, 0x7000UL, 0x2000UL, 0x6000UL)]
    public void ARuntimeHandlerThatMovedTheProgramCounterOrTheStackPointerRecovered(ulong ip0, ulong sp0, ulong ip1, ulong sp1)
    {
        Assert.True(RecoveryCheck.Recovered(ip0, sp0, ip1, sp1));
    }

    [Fact]
    public void AnUnchangedContextMeansTheFaultIsStillThere()
    {
        Assert.False(RecoveryCheck.Recovered(0x1000, 0x7000, 0x1000, 0x7000));
    }
}
