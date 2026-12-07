using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

public class StartupRouteTests
{
    private const string T = "00000000-0000-4000-8000-000000000001";

    [Fact]
    public void A_fresh_install_goes_to_setup() =>
        Assert.Equal(StartupRoute.Setup, StartupRouteDecider.Decide(new SavedConfig(), PlaygroundPlatform.Android));

    [Fact]
    public void After_a_launch_it_goes_to_the_tabs() =>
        Assert.Equal(StartupRoute.Tabs, StartupRouteDecider.Decide(new SavedConfig { EverLaunched = true }, PlaygroundPlatform.Android));

    [Fact]
    public void Auto_launch_with_a_token_launches_first()
    {
        var c = new SavedConfig { EverLaunched = true, AutoLaunchNextStart = true, AndroidToken = T };
        Assert.Equal(StartupRoute.AutoLaunchThenTabs, StartupRouteDecider.Decide(c, PlaygroundPlatform.Android));
    }

    [Fact]
    public void Auto_launch_uses_the_token_of_the_running_platform()
    {
        var c = new SavedConfig { EverLaunched = true, AutoLaunchNextStart = true, AndroidToken = T };
        Assert.Equal(StartupRoute.Setup, StartupRouteDecider.Decide(c, PlaygroundPlatform.Ios));
    }

    [Fact]
    public void Auto_launch_without_ever_launching_still_goes_to_setup()
    {
        var c = new SavedConfig { AutoLaunchNextStart = true, IosToken = T };
        Assert.Equal(StartupRoute.Setup, StartupRouteDecider.Decide(c, PlaygroundPlatform.Ios));
    }
}
