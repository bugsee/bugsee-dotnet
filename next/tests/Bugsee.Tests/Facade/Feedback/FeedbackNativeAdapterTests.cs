using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Feedback;
using Xunit;

namespace BugseePlugin.Tests.Facade.Feedback;

internal sealed class FakeFeedbackNative : IFeedbackNative
{
    public List<string> Calls { get; } = new();
    public Action<string[]>? Received { get; private set; }
    public Action<string>? Sent { get; private set; }
    public bool Throw { get; set; }
    public bool Available { get; set; } = true;

    public bool IsAvailable() => Available;

    public void Show()
    {
        Calls.Add("Show");
        if (Throw) throw new InvalidOperationException("SECRET-NATIVE");
    }

    public void SetGreeting(string? greeting)
    {
        Calls.Add("SetGreeting " + (greeting ?? "null"));
        if (Throw) throw new InvalidOperationException("SECRET-NATIVE");
    }

    public void SetHandlers(Action<string[]>? received, Action<string>? sent)
    {
        Calls.Add(received == null && sent == null ? "SetHandlers null" : "SetHandlers set");
        Received = received;
        Sent = sent;
        if (Throw) throw new InvalidOperationException("SECRET-NATIVE");
    }
}

internal sealed class RecordingListener : IFeedbackListener
{
    public List<string[]> Received { get; } = new();
    public List<string?> Sent { get; } = new();
    public bool Throw { get; set; }

    public void OnMessagesReceived(IReadOnlyList<string?>? messages)
    {
        Received.Add(messages == null ? new[] { "<null-list>" } : new List<string?>(messages).ConvertAll(m => m ?? "<null>").ToArray());
        if (Throw) throw new InvalidOperationException("SECRET-LISTENER");
    }

    public void OnMessageSent(string? message)
    {
        Sent.Add(message);
        if (Throw) throw new InvalidOperationException("SECRET-LISTENER");
    }
}

public class FeedbackNativeAdapterTests
{
    [Fact]
    public void ShowAndGreetingForwardToTheNative()
    {
        var native = new FakeFeedbackNative();
        var adapter = new FeedbackNativeAdapter(native);
        adapter.Show();
        adapter.SetGreeting("Hi");
        adapter.SetGreeting(null);
        Assert.Equal(new[] { "Show", "SetGreeting Hi", "SetGreeting null" }, native.Calls);
    }

    [Fact]
    public void ASetListenerInstallsBothHandlersAndNullRemovesThem()
    {
        var native = new FakeFeedbackNative();
        var adapter = new FeedbackNativeAdapter(native);
        adapter.SetListener(new RecordingListener());
        Assert.NotNull(native.Received);
        Assert.NotNull(native.Sent);
        adapter.SetListener(null);
        Assert.Null(native.Received);
        Assert.Null(native.Sent);
        Assert.Equal(new[] { "SetHandlers set", "SetHandlers null" }, native.Calls);
    }

    [Fact]
    public void NativeCallbacksReachTheListener()
    {
        var native = new FakeFeedbackNative();
        var listener = new RecordingListener();
        new FeedbackNativeAdapter(native).SetListener(listener);
        native.Received!(new[] { "a", "b" });
        native.Sent!("mine");
        Assert.Equal(new[] { "a", "b" }, Assert.Single(listener.Received));
        Assert.Equal(new string?[] { "mine" }, listener.Sent);
    }

    [Fact]
    public void AThrowingListenerNeverUnwindsIntoNative()
    {
        var native = new FakeFeedbackNative();
        var listener = new RecordingListener { Throw = true };
        new FeedbackNativeAdapter(native).SetListener(listener);
        native.Received!(new[] { "a" });
        native.Sent!("m");
        Assert.Single(listener.Received);
        Assert.Single(listener.Sent);
    }

    [Fact]
    public void ANullArrayFromNativeIsAnEmptyListNotACrash()
    {
        var native = new FakeFeedbackNative();
        var listener = new RecordingListener();
        new FeedbackNativeAdapter(native).SetListener(listener);
        native.Received!(null!);
        Assert.Empty(Assert.Single(listener.Received));
    }

    [Fact]
    public void ReplacingTheListenerStopsTheOldOne()
    {
        var native = new FakeFeedbackNative();
        var adapter = new FeedbackNativeAdapter(native);
        var first = new RecordingListener();
        var second = new RecordingListener();
        adapter.SetListener(first);
        var oldSent = native.Sent!;
        var oldReceived = native.Received!;
        adapter.SetListener(second);
        oldSent("late");
        oldReceived(new[] { "late" });
        Assert.Empty(first.Sent);
        Assert.Empty(first.Received);
        native.Sent!("now");
        Assert.Equal(new string?[] { "now" }, second.Sent);
    }
}

public class FeedbackRegistrarTests
{
    [Fact]
    public void RegisterPutsAnExtensionInTheHubOnce()
    {
        var hub = new FeedbackHub();
        var created = 0;
        var registrar = new FeedbackRegistrar(hub, () => { created++; return new FakeFeedbackNative(); });
        Assert.True(registrar.Register());
        var first = hub.Extension;
        Assert.NotNull(first);
        Assert.True(registrar.Register());
        Assert.Same(first, hub.Extension);
        Assert.Equal(1, created);
        Assert.True(registrar.IsRegistered);
    }

    [Fact]
    public void AGreetingSetBeforeRegistrationIsAppliedWhenItRegisters()
    {
        var hub = new FeedbackHub();
        hub.SetGreeting("Early");
        var native = new FakeFeedbackNative();
        new FeedbackRegistrar(hub, () => native).Register();
        Assert.Contains("SetGreeting Early", native.Calls);
    }

    [Fact]
    public void AFactoryThatThrowsIsFalseWithoutThrowingAndCanBeRetried()
    {
        var hub = new FeedbackHub();
        var fail = true;
        var registrar = new FeedbackRegistrar(hub, () => fail ? throw new InvalidOperationException("SECRET") : new FakeFeedbackNative());
        Assert.False(registrar.Register());
        Assert.False(registrar.IsRegistered);
        Assert.Null(hub.Extension);
        fail = false;
        Assert.True(registrar.Register());
        Assert.NotNull(hub.Extension);
    }

    [Fact]
    public void ANullNativeMeansNotRegisteredAndNoExtension()
    {
        var hub = new FeedbackHub();
        var registrar = new FeedbackRegistrar(hub, () => null);
        Assert.False(registrar.Register());
        Assert.Null(hub.Extension);
    }

    [Fact]
    public void ANativeThatSaysItIsNotAvailableIsNotRegisteredAndCanBeRetried()
    {
        var hub = new FeedbackHub();
        var native = new FakeFeedbackNative { Available = false };
        var registrar = new FeedbackRegistrar(hub, () => native);
        Assert.False(registrar.Register());
        Assert.False(registrar.IsRegistered);
        Assert.Null(hub.Extension);
        native.Available = true;
        Assert.True(registrar.Register());
        Assert.NotNull(hub.Extension);
    }

    [Fact]
    public void AnAvailabilityCheckThatThrowsIsFalseWithoutThrowing()
    {
        var hub = new FeedbackHub();
        var registrar = new FeedbackRegistrar(hub, () => new ThrowingAvailability());
        Assert.False(registrar.Register());
        Assert.Null(hub.Extension);
    }

    private sealed class ThrowingAvailability : IFeedbackNative
    {
        public bool IsAvailable() => throw new InvalidOperationException("SECRET-NATIVE");
        public void Show() { }
        public void SetGreeting(string? greeting) { }
        public void SetHandlers(Action<string[]>? received, Action<string>? sent) { }
    }

    [Fact]
    public void ConcurrentRegistersCreateOnlyOneNative()
    {
        var hub = new FeedbackHub();
        var created = 0;
        var registrar = new FeedbackRegistrar(hub, () => { System.Threading.Interlocked.Increment(ref created); return new FakeFeedbackNative(); });
        System.Threading.Tasks.Parallel.For(0, 32, _ => registrar.Register());
        Assert.Equal(1, created);
    }

    [Fact]
    public void ARegisterBeforeTheNativeExtensionExistsIsRetriedWhenTheAppShowsFeedback()
    {
        var hub = new FeedbackHub();
        var native = new FakeFeedbackNative { Available = false };
        var registrar = new FeedbackRegistrar(hub, () => native);
        Assert.False(registrar.Register()); // before launch: the SDK has not created the extension yet
        native.Available = true;            // launched

        Assert.True(hub.Show());
        Assert.True(registrar.IsRegistered);
        Assert.Contains("Show", native.Calls);
    }

    [Fact]
    public void ARegisterBeforeTheNativeExtensionExistsIsRetriedWhenTheAppSetsTheGreetingOrHandler()
    {
        var hub = new FeedbackHub();
        var native = new FakeFeedbackNative { Available = false };
        new FeedbackRegistrar(hub, () => native).Register();
        native.Available = true;

        hub.SetGreeting("Hi");
        Assert.Contains("SetGreeting Hi", native.Calls);
        Assert.NotNull(hub.Extension);
    }

    [Fact]
    public void ARegisterBeforeTheNativeExtensionExistsIsRetriedWhenTheSdkLaunches()
    {
        var hub = new FeedbackHub();
        var native = new FakeFeedbackNative { Available = false };
        Action? onLaunched = null;
        var registrar = new FeedbackRegistrar(hub, () => native, retry => onLaunched = retry);
        Assert.False(registrar.Register());
        Assert.NotNull(onLaunched); // the registrar asked to be told about the launch

        native.Available = true;
        onLaunched!();
        Assert.True(registrar.IsRegistered);
        Assert.NotNull(hub.Extension);
    }
}
