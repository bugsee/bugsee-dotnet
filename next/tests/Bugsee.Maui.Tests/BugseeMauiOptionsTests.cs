using BugseePlugin.Maui;
using Xunit;

namespace BugseePlugin.Maui.Tests;

public class BugseeMauiOptionsTests
{
    [Fact]
    public void TheManagedViewTreeAndItsAutomationIdsAreOnByDefault()
    {
        var o = new BugseeMauiOptions();
        Assert.True(o.CaptureManagedViewTree);
        Assert.True(o.IncludeAutomationIds);
    }

    [Fact]
    public void BothSwitchesCanBeTurnedOffIndependently()
    {
        var o = new BugseeMauiOptions { CaptureManagedViewTree = false };
        Assert.False(o.CaptureManagedViewTree);
        Assert.True(o.IncludeAutomationIds);
        o.IncludeAutomationIds = false;
        Assert.False(o.IncludeAutomationIds);
    }
}
