using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Maui;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Xunit;

namespace BugseePlugin.Maui.Tests;

[CollectionDefinition("SecureViewSink", DisableParallelization = true)]
public sealed class SecureViewSinkCollection { }

/// <summary>BugseeSecure.IsSecure must reach the native secure-view API (V finding: the screenshot showed a BugseeSecure entry unmasked on both platforms).</summary>
[Collection("SecureViewSink")]
public sealed class BugseeSecureNativeTests : IDisposable
{
    private sealed class FakeSink : ISecureViewSink
    {
        public readonly List<string> Calls = new();
        public void Add(object nativeView) => Calls.Add("add:" + nativeView);
        public void Remove(object nativeView) => Calls.Add("remove:" + nativeView);
    }

    private sealed class FakeHandler : IViewHandler
    {
        public FakeHandler(object native) { PlatformView = native; }
        public object? PlatformView { get; }
        public object? ContainerView => null;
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

    private readonly FakeSink _sink = new();
    private readonly ISecureViewSink? _previous = SecureViewSink.Current;

    public BugseeSecureNativeTests() => SecureViewSink.Current = _sink;

    public void Dispose() => SecureViewSink.Current = _previous;

    [Fact]
    public void AHandlerThatArrivesAfterTheMarkIsRegistered()
    {
        var entry = new Entry();
        BugseeSecure.SetIsSecure(entry, true);
        Assert.Empty(_sink.Calls);
        entry.Handler = new FakeHandler("v1");
        Assert.Equal(new[] { "add:v1" }, _sink.Calls);
    }

    [Fact]
    public void AMarkOnAnElementThatAlreadyHasAHandlerIsRegistered()
    {
        var entry = new Entry { Handler = new FakeHandler("v1") };
        BugseeSecure.SetIsSecure(entry, true);
        Assert.Equal(new[] { "add:v1" }, _sink.Calls);
    }

    [Fact]
    public void UnsettingTheMarkRemovesTheNativeView()
    {
        var entry = new Entry { Handler = new FakeHandler("v1") };
        BugseeSecure.SetIsSecure(entry, true);
        BugseeSecure.SetIsSecure(entry, false);
        Assert.Equal(new[] { "add:v1", "remove:v1" }, _sink.Calls);
        entry.Handler = new FakeHandler("v2");
        Assert.Equal(2, _sink.Calls.Count);
    }

    [Fact]
    public void DisconnectingTheHandlerRemovesTheNativeView()
    {
        var entry = new Entry { Handler = new FakeHandler("v1") };
        BugseeSecure.SetIsSecure(entry, true);
        entry.Handler = null;
        Assert.Equal(new[] { "add:v1", "remove:v1" }, _sink.Calls);
    }

    [Fact]
    public void AReplacedHandlerMovesTheRegistration()
    {
        var entry = new Entry { Handler = new FakeHandler("v1") };
        BugseeSecure.SetIsSecure(entry, true);
        entry.Handler = new FakeHandler("v2");
        Assert.Equal(new[] { "add:v1", "remove:v1", "add:v2" }, _sink.Calls);
    }

    [Fact]
    public void AnUnmarkedElementIsNeverRegistered()
    {
        var entry = new Entry { Handler = new FakeHandler("v1") };
        entry.Handler = new FakeHandler("v2");
        Assert.Empty(_sink.Calls);
    }

    [Fact]
    public void MarkingTwiceRegistersOnce()
    {
        var entry = new Entry { Handler = new FakeHandler("v1") };
        BugseeSecure.SetIsSecure(entry, true);
        BugseeSecure.SetIsSecure(entry, true);
        Assert.Equal(new[] { "add:v1" }, _sink.Calls);
    }

    [Fact]
    public void ASinkThatThrowsNeverReachesTheApp()
    {
        SecureViewSink.Current = new ThrowingSink();
        var entry = new Entry { Handler = new FakeHandler("v1") };
        Assert.Null(Record.Exception(() => BugseeSecure.SetIsSecure(entry, true)));
        Assert.Null(Record.Exception(() => entry.Handler = null));
    }

    private sealed class ThrowingSink : ISecureViewSink
    {
        public void Add(object nativeView) => throw new InvalidOperationException("x");
        public void Remove(object nativeView) => throw new InvalidOperationException("x");
    }

    [Fact]
    public void NoSinkIsNoOp()
    {
        SecureViewSink.Current = null;
        var entry = new Entry { Handler = new FakeHandler("v1") };
        Assert.Null(Record.Exception(() => BugseeSecure.SetIsSecure(entry, true)));
    }
}
