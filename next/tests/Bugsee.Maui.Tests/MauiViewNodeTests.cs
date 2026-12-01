using System.Linq;
using BugseePlugin.Maui;
using BugseePlugin.Internal.Maui;
using Microsoft.Maui.Controls;
using Xunit;

namespace BugseePlugin.Maui.Tests;

public class MauiViewNodeTests
{
    private static MauiViewNode N(Element e, bool automationIds = true) => new MauiNodeFactory(automationIds).For(e);

    [Fact]
    public void ElementsMapToTheNeutralKinds()
    {
        Assert.Equal(BugseeViewNodeKind.Window, N(new Window()).Kind);
        Assert.Equal(BugseeViewNodeKind.Page, N(new ContentPage()).Kind);
        Assert.Equal(BugseeViewNodeKind.Layout, N(new VerticalStackLayout()).Kind);
        Assert.Equal(BugseeViewNodeKind.Layout, N(new Grid()).Kind);
        Assert.Equal(BugseeViewNodeKind.View, N(new Button()).Kind);
        Assert.Equal(BugseeViewNodeKind.Composite, N(new ShellItem()).Kind);
        Assert.Equal(BugseeViewNodeKind.Composite, N(new ShellContent()).Kind);
        Assert.Equal(BugseeViewNodeKind.Composite, N(new TextCell()).Kind);
    }

    [Fact]
    public void TheTypeNameIsTheFullNameAndTheBaseIsTheNearestMauiType()
    {
        var n = N(new MyPage());
        Assert.Equal("BugseePlugin.Maui.Tests.MauiViewNodeTests+MyPage", n.TypeName);
        Assert.Equal("Microsoft.Maui.Controls.ContentPage", n.BaseTypeName);
        var b = N(new Button());
        Assert.Equal("Microsoft.Maui.Controls.Button", b.TypeName);
        Assert.Null(b.BaseTypeName);
    }

    private sealed class MyPage : ContentPage { }

    [Fact]
    public void FlagsAreCopiedFromTheElement()
    {
        var b = new Button { IsVisible = false, Opacity = 0.25, IsEnabled = false, InputTransparent = true, ZIndex = 7 };
        var n = N(b);
        Assert.False(n.IsVisible);
        Assert.Equal(0.25, n.Opacity);
        Assert.False(n.IsEnabled);
        Assert.True(n.InputTransparent);
        Assert.Equal(7, n.ZIndex);
    }

    [Fact]
    public void AutomationIdAndStyleIdAreReadOnlyWhenAllowed()
    {
        var b = new Button { AutomationId = "Login", StyleId = "loginButton" };
        Assert.Equal("Login", N(b).AutomationId);
        Assert.Equal("loginButton", N(b).StyleId);
        Assert.Null(N(b, automationIds: false).AutomationId);
        Assert.Equal("loginButton", N(b, automationIds: false).StyleId);
    }

    [Fact]
    public void APasswordEntryAndAnElementMarkedSecureAreSecureBoundaries()
    {
        Assert.False(N(new Entry()).IsSecureBoundary);
        Assert.True(N(new Entry { IsPassword = true }).IsSecureBoundary);
        var l = new Label();
        Assert.False(N(l).IsSecureBoundary);
        BugseeSecure.SetIsSecure(l, true);
        Assert.True(N(l).IsSecureBoundary);
        var g = new Grid();
        BugseeSecure.SetIsSecure(g, true);
        Assert.True(N(g).IsSecureBoundary);
    }

    [Fact]
    public void TheSecureFlagDefaultsToFalse()
    {
        Assert.False(BugseeSecure.GetIsSecure(new Label()));
    }

    [Fact]
    public void ContentKindsFollowTheDesignVocabulary()
    {
        Assert.Equal(BugseeViewContentKind.None, N(new Label()).Content);
        Assert.Equal(BugseeViewContentKind.Image, N(new Image()).Content);
        Assert.Equal(BugseeViewContentKind.Image, N(new ImageButton()).Content);
        Assert.Equal(BugseeViewContentKind.Web, N(new WebView()).Content);
        Assert.Equal(BugseeViewContentKind.Drawing, N(new GraphicsView()).Content);
    }

    [Fact]
    public void ChildrenAreTheVisualChildrenAndTheSameElementIsTheSameNode()
    {
        var f = new MauiNodeFactory(true);
        var grid = new Grid();
        var a = new Label();
        var b = new Button();
        grid.Add(a);
        grid.Add(b);
        var node = f.For(grid);
        var kids = node.Children;
        Assert.Equal(2, kids.Count);
        Assert.Same(f.For(a), kids[0]);
        Assert.Same(f.For(b), kids[1]);
        Assert.Same(node.Children[0], kids[0]);
    }

    [Fact]
    public void ANodeWithoutAHandlerHasNoPlatformHandle()
    {
        Assert.Null(N(new Button()).PlatformHandle);
    }

    [Fact]
    public void AWindowHasItsContentPageAsAChild()
    {
        var w = new Window(new ContentPage());
        var node = N(w);
        Assert.Single(node.Children);
        Assert.Equal(BugseeViewNodeKind.Page, node.Children[0].Kind);
    }

    [Fact]
    public void ANodeNeverReturnsChildrenThatAreNotElements()
    {
        var node = N(new Button());
        Assert.Empty(node.Children);
    }
}
