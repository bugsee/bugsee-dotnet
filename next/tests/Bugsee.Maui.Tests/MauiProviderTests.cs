using System.Linq;
using BugseePlugin.Maui;
using BugseePlugin.Internal.Maui;
using Microsoft.Maui.Controls;
using Xunit;

namespace BugseePlugin.Maui.Tests;

public class MauiProviderTests
{
    private static MauiTreeProvider P(Application? app, BugseeMauiOptions? o = null) => new MauiTreeProvider(() => app, o ?? new BugseeMauiOptions());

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
        Assert.Equal(typeof(MyApp).FullName, P(new MyApp()).RootTypeName);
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
        var app = new MyApp();
        var w1 = new Window(new ContentPage());
        app.OpenWindow(w1);
        var roots = P(app).GetRoots();
        Assert.Single(roots);
        Assert.Equal(BugseeViewNodeKind.Window, roots[0].Kind);
        Assert.Single(roots[0].Children);
    }

    [Fact]
    public void ExtraRootsFollowTheWindows()
    {
        var app = new MyApp();
        app.OpenWindow(new Window(new ContentPage()));
        var o = new BugseeMauiOptions();
        var extra = new ContentPage();
        o.ExtraRoots.Add(extra);
        var roots = P(app, o).GetRoots();
        Assert.Equal(2, roots.Count);
        Assert.Equal(BugseeViewNodeKind.Page, roots[1].Kind);
    }

    [Fact]
    public void ANullExtraRootIsSkipped()
    {
        var o = new BugseeMauiOptions();
        o.ExtraRoots.Add(null!);
        Assert.Empty(P(null, o).GetRoots());
    }

    [Fact]
    public void AnApplicationAccessorThatThrowsGivesNoRoots()
    {
        var p = new MauiTreeProvider(() => throw new System.InvalidOperationException("x"), new BugseeMauiOptions());
        Assert.Empty(p.GetRoots());
    }

    [Fact]
    public void TheAutomationIdOptionReachesTheNodes()
    {
        var app = new MyApp();
        var page = new ContentPage { AutomationId = "Home" };
        app.OpenWindow(new Window(page));
        var on = P(app).GetRoots()[0].Children[0];
        Assert.Equal("Home", on.AutomationId);
        var off = P(app, new BugseeMauiOptions { IncludeAutomationIds = false }).GetRoots()[0].Children[0];
        Assert.Null(off.AutomationId);
    }

    [Fact]
    public void EachCallStartsAFreshNodeCache()
    {
        var app = new MyApp();
        var w = new Window(new ContentPage());
        app.OpenWindow(w);
        var p = P(app);
        Assert.NotSame(p.GetRoots()[0], p.GetRoots()[0]);
    }
}
