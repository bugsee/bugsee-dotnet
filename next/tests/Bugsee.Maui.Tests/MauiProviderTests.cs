using System.Linq;
using BugseePlugin.Maui;
using BugseePlugin.Internal.Maui;
using Microsoft.Maui.Controls;
using Xunit;

namespace BugseePlugin.Maui.Tests;

public class MauiProviderTests
{
    private static MauiTreeProvider P(Window[]? windows, BugseeMauiOptions? o = null, object? app = null) => new MauiTreeProvider(() => windows, () => app, o ?? new BugseeMauiOptions());

    [Fact]
    public void ItNamesTheFrameworkAndItsVersion()
    {
        var p = P(null);
        Assert.Equal("maui", p.Framework);
        Assert.False(string.IsNullOrEmpty(p.FrameworkVersion));
        Assert.Equal("Microsoft.Maui.Controls.Application", P(null).RootTypeName);
    }

    [Fact]
    public void RootTypeNameIsTheApplicationsType()
    {
        Assert.Equal(typeof(MyApp).FullName, P(null, null, new MyApp()).RootTypeName);
    }

    private sealed class MyApp : Application { }

    [Fact]
    public void NoApplicationMeansNoRoots()
    {
        Assert.Empty(P(null).GetRoots());
    }

    [Fact]
    public void TheRootsAreTheApplicationsWindowsAsWindowNodes()
    {
        var roots = P(new[] { new Window(new ContentPage()) }).GetRoots();
        Assert.Single(roots);
        Assert.Equal(BugseeViewNodeKind.Window, roots[0].Kind);
        Assert.Single(roots[0].Children);
    }

    [Fact]
    public void ExtraRootsFollowTheWindows()
    {
        var o = new BugseeMauiOptions();
        var extra = new ContentPage();
        o.ExtraRoots.Add(extra);
        var roots = P(new[] { new Window(new ContentPage()) }, o).GetRoots();
        Assert.Equal(2, roots.Count);
        Assert.Equal(BugseeViewNodeKind.Page, roots[1].Kind);
    }

    [Fact]
    public void ANullExtraRootIsSkipped()
    {
        var o = new BugseeMauiOptions();
        o.ExtraRoots.Add(null!);
        o.ExtraRoots.Add(new ContentPage());
        Assert.Single(P(null, o).GetRoots());
    }

    [Fact]
    public void AnApplicationAccessorThatThrowsGivesNoRoots()
    {
        var p = new MauiTreeProvider(() => throw new System.InvalidOperationException("x"), () => null, new BugseeMauiOptions());
        Assert.Empty(p.GetRoots());
    }

    [Fact]
    public void TheAutomationIdOptionReachesTheNodes()
    {
        var windows = new[] { new Window(new ContentPage { AutomationId = "Home" }) };
        var on = P(windows).GetRoots()[0].Children[0];
        Assert.Equal("Home", on.AutomationId);
        var off = P(windows, new BugseeMauiOptions { IncludeAutomationIds = false }).GetRoots()[0].Children[0];
        Assert.Null(off.AutomationId);
    }

    [Fact]
    public void EachCallStartsAFreshNodeCache()
    {
        var p = P(new[] { new Window(new ContentPage()) });
        Assert.NotSame(p.GetRoots()[0], p.GetRoots()[0]);
    }
}
