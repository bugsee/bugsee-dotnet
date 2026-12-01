using Microsoft.Maui.Controls;
using Xunit;

namespace BugseePlugin.Maui.Tests;

/// <summary>Public members never throw into app code: a null element answers false or does nothing.</summary>
public class BugseeSecureGuardTests
{
    [Fact]
    public void GetIsSecureOfNullIsFalse() => Assert.False(BugseeSecure.GetIsSecure(null!));

    [Fact]
    public void SetIsSecureOnNullDoesNothing() => BugseeSecure.SetIsSecure(null!, true);

    [Fact]
    public void ARealElementStillRoundTrips()
    {
        var label = new Label();
        Assert.False(BugseeSecure.GetIsSecure(label));
        BugseeSecure.SetIsSecure(label, true);
        Assert.True(BugseeSecure.GetIsSecure(label));
    }
}
