using System;
using BugseePlugin.Internal.Maui;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Xunit;

namespace BugseePlugin.Maui.Tests;

public class MauiHandlesTests
{
    private sealed class ElementOnly : IElementHandler
    {
        public object? Native;
        public bool Throws;
        public object? PlatformView { get { if (Throws) throw new InvalidOperationException("no view"); return Native; } }
        public IElement? VirtualView => null;
        public IMauiContext? MauiContext => null;
        object? IElementHandler.PlatformView => PlatformView;
        public void SetMauiContext(IMauiContext mauiContext) { }
        public void SetVirtualView(IElement view) { }
        public void UpdateValue(string property) { }
        public void Invoke(string command, object? args = null) { }
        public void DisconnectHandler() { }
    }

    private sealed class ViewHandlerFake : IViewHandler
    {
        public object? Native;
        public object? Container;
        public bool ContainerThrows;
        public object? PlatformView => Native;
        public object? ContainerView { get { if (ContainerThrows) throw new InvalidOperationException("boom"); return Container; } }
        public bool HasContainer { get; set; }
        public IView? VirtualView => null;
        IElement? IElementHandler.VirtualView => null;
        public IMauiContext? MauiContext => null;
        public void SetMauiContext(IMauiContext mauiContext) { }
        public void SetVirtualView(IElement view) { }
        public void UpdateValue(string property) { }
        public void Invoke(string command, object? args = null) { }
        public void DisconnectHandler() { }
        public Microsoft.Maui.Graphics.Size GetDesiredSize(double widthConstraint, double heightConstraint) => default;
        public void PlatformArrange(Microsoft.Maui.Graphics.Rect frame) { }
    }

    [Fact]
    public void NoHandlerIsNoHandle()
    {
        Assert.Null(MauiHandles.Read(null));
    }

    [Fact]
    public void AnElementHandlerGivesItsPlatformView()
    {
        var native = new object();
        Assert.Same(native, MauiHandles.Read(new ElementOnly { Native = native }));
    }

    [Fact]
    public void AViewHandlerPrefersTheContainerViewAndFallsBackToThePlatformView()
    {
        var native = new object();
        var container = new object();
        Assert.Same(container, MauiHandles.Read(new ViewHandlerFake { Native = native, Container = container }));
        Assert.Same(native, MauiHandles.Read(new ViewHandlerFake { Native = native, Container = null }));
    }

    [Fact]
    public void AHandlerThatThrowsIsNoHandleAndNeverThrows()
    {
        Assert.Null(MauiHandles.Read(new ElementOnly { Throws = true }));
        Assert.Same(null, MauiHandles.Read(new ViewHandlerFake { ContainerThrows = true, Native = null }));
    }

    [Fact]
    public void AThrowingContainerViewStillFallsBackToThePlatformView()
    {
        var native = new object();
        Assert.Same(native, MauiHandles.Read(new ViewHandlerFake { ContainerThrows = true, Native = native }));
    }

    [Fact]
    public void AnElementWithAHandlerYieldsTheHandleThroughItsNode()
    {
        var native = new object();
        var b = new Button();
        b.Handler = new ViewHandlerFake { Native = native };
        Assert.Same(native, new MauiNodeFactory(true).For(b).PlatformHandle);
    }
}
