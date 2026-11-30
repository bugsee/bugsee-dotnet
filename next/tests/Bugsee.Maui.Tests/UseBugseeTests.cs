using System;
using BugseePlugin.Maui;
using Microsoft.Maui.Hosting;
using Xunit;

namespace BugseePlugin.Maui.Tests;

public class UseBugseeTests
{
    [Fact]
    public void ItReturnsTheBuilderForChaining()
    {
        var b = MauiApp.CreateBuilder();
        Assert.Same(b, b.UseBugsee());
    }

    [Fact]
    public void ItRunsTheConfigureCallbackOnce()
    {
        var b = MauiApp.CreateBuilder();
        var n = 0;
        b.UseBugsee(o => { n++; o.CaptureManagedViewTree = false; });
        Assert.Equal(1, n);
    }

    [Fact]
    public void ACallbackThatThrowsNeverReachesTheApp()
    {
        var b = MauiApp.CreateBuilder();
        var ex = Record.Exception(() => b.UseBugsee(_ => throw new InvalidOperationException("secret user value")));
        Assert.Null(ex);
    }

    [Fact]
    public void ANullBuilderIsReturnedAsIs()
    {
        MauiAppBuilder? b = null;
        Assert.Null(b!.UseBugsee());
    }
}
