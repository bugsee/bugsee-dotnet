using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using BugseePlugin.Internal.Facade.Exceptions;
using Xunit;

namespace BugseePlugin.Tests.Facade.Exceptions;

internal sealed class FakeExceptionsApi : IExceptionsNativeApi
{
    public bool Launched { get; set; } = true;

    public bool NativeCompletion { get; set; }

    public bool Throw { get; set; }

    public List<string> Events { get; } = new();

    public List<Action<bool>?> Completions { get; } = new();

    public Action<Action<bool>?>? OnCall { get; set; }

    public bool IsLaunched => Launched;

    public bool CompletesNatively => NativeCompletion;

    public void LogHandled(ManagedExceptionPayload payload, string domain, int skipFrames, Action<bool>? completion) =>
        Record("handled:" + domain + ":" + skipFrames, completion);

    public void LogUnhandled(ManagedExceptionPayload payload, Action<bool>? completion) => Record("unhandled", completion);

    private void Record(string what, Action<bool>? completion)
    {
        Events.Add(what);
        Completions.Add(completion);
        if (Throw)
        {
            throw new InvalidOperationException("native says SECRET-VALUE-123");
        }
        OnCall?.Invoke(completion);
    }
}

/// <summary>The shared completion rules of the platform exception seams (phase b); platform classes keep only conversions.</summary>
public class NativeExceptionsAdapterTests
{
    private static readonly ManagedExceptionPayload Payload = new("DotnetManagedException", "{}", "sig");

    private static NativeExceptionsAdapter Make(FakeExceptionsApi api, TimeSpan? wait = null, IExceptionHookSource? hooks = null, IProcessTerminator? terminator = null) =>
        new(api, hooks ?? new FakeExceptionHooks(), terminator ?? new FakeTerminator(), wait);

    [Fact]
    public void RunningMirrorsTheNativeLaunchedFlag()
    {
        var api = new FakeExceptionsApi();
        var adapter = Make(api);
        Assert.True(adapter.IsRunning);
        api.Launched = false;
        Assert.False(adapter.IsRunning);
    }

    [Fact]
    public void HooksAndTerminatorAreTheOnesPassedIn()
    {
        var hooks = new FakeExceptionHooks();
        var terminator = new FakeTerminator();
        var adapter = Make(new FakeExceptionsApi(), hooks: hooks, terminator: terminator);
        Assert.Same(hooks, adapter.Hooks);
        Assert.Same(terminator, adapter.Terminator);
    }

    [Fact]
    public void WithoutANativeCompletionTheHandledCallCompletesTrueAfterTheCallReturned()
    {
        var api = new FakeExceptionsApi();
        var order = new List<string>();
        api.OnCall = _ => order.Add("native");
        Make(api).LogException(Payload, "dom", 3, ok => order.Add("done:" + ok));
        Assert.Equal(new[] { "native", "done:True" }, order);
        Assert.Equal("handled:dom:3", Assert.Single(api.Events));
        Assert.Null(api.Completions[0]);
    }

    [Fact]
    public void WithANativeCompletionTheHandledCallWaitsForIt()
    {
        var api = new FakeExceptionsApi { NativeCompletion = true };
        var answers = new List<bool>();
        Make(api).LogException(Payload, "d", 0, answers.Add);
        Assert.Empty(answers);
        api.Completions[0]!(false);
        Assert.Equal(new[] { false }, answers);
    }

    [Fact]
    public void ANativeThatThrowsNeverReportsSuccess()
    {
        var api = new FakeExceptionsApi { Throw = true };
        var answers = new List<bool>();
        Assert.Throws<InvalidOperationException>(() => Make(api).LogException(Payload, "d", 0, answers.Add));
        Assert.Empty(answers);
    }

    [Fact]
    public void WithoutANativeCompletionTheUnhandledCallCompletesTrueEvenWhileTerminating()
    {
        var api = new FakeExceptionsApi();
        var answers = new List<bool>();
        Make(api).LogUnhandledException(Payload, true, answers.Add);
        Assert.Equal(new[] { true }, answers);
        Assert.Equal("unhandled", Assert.Single(api.Events));
    }

    [Fact]
    public void ALiveUnhandledCallDoesNotWaitForTheNativeCompletion()
    {
        var api = new FakeExceptionsApi { NativeCompletion = true };
        var answers = new List<bool>();
        var watch = Stopwatch.StartNew();
        Make(api, TimeSpan.FromSeconds(30)).LogUnhandledException(Payload, false, answers.Add);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5));
        Assert.Empty(answers);
    }

    [Fact]
    public void ADyingProcessReturnsAtOnceWhenTheNativeCompletesInline()
    {
        var api = new FakeExceptionsApi { NativeCompletion = true, OnCall = c => c!(true) };
        var answers = new List<bool>();
        var watch = Stopwatch.StartNew();
        Make(api, TimeSpan.FromSeconds(30)).LogUnhandledException(Payload, true, answers.Add);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5));
        Assert.Equal(new[] { true }, answers);
    }

    [Fact]
    public void ADyingProcessWaitsForALateNativeCompletion()
    {
        var api = new FakeExceptionsApi { NativeCompletion = true };
        var answers = new List<bool>();
        api.OnCall = c => new Thread(() => { Thread.Sleep(150); c!(true); }).Start();
        Make(api, TimeSpan.FromSeconds(30)).LogUnhandledException(Payload, true, answers.Add);
        Assert.Equal(new[] { true }, answers);
    }

    [Fact]
    public void ADyingProcessGivesUpAfterTheBoundWhenTheNativeNeverCompletes()
    {
        var api = new FakeExceptionsApi { NativeCompletion = true };
        var answers = new List<bool>();
        var watch = Stopwatch.StartNew();
        Make(api, TimeSpan.FromMilliseconds(200)).LogUnhandledException(Payload, true, answers.Add);
        Assert.InRange(watch.Elapsed, TimeSpan.FromMilliseconds(150), TimeSpan.FromSeconds(10));
        Assert.Empty(answers);
    }

    [Fact]
    public void TheDefaultBoundIsTwoSeconds() => Assert.Equal(TimeSpan.FromSeconds(2), NativeExceptionsAdapter.DefaultTerminatingWait);
}

/// <summary>The platform hook (Android raiser, iOS marshalling) over a platform event.</summary>
public class PlatformHookRelayTests
{
    private sealed class FakeEvent : IPlatformUnhandledEvent
    {
        public Action<Exception>? Handler { get; private set; }

        public int Subscribes { get; private set; }

        public int Unsubscribes { get; private set; }

        public void Subscribe(Action<Exception> handler)
        {
            Subscribes++;
            Handler = handler;
        }

        public void Unsubscribe()
        {
            Unsubscribes++;
            Handler = null;
        }
    }

    private sealed class Sink : IExceptionHookSink
    {
        public List<(Exception Ex, bool Terminating)> Platform { get; } = new();

        public bool Throw { get; set; }

        public void OnAppDomainUnhandled(object? exceptionObject, bool isTerminating) { }

        public void OnUnobservedTask(AggregateException exception) { }

        public void OnPlatformUnhandled(Exception exception, bool isTerminating)
        {
            Platform.Add((exception, isTerminating));
            if (Throw)
            {
                throw new InvalidOperationException("sink says SECRET-VALUE-123");
            }
        }
    }

    [Fact]
    public void AttachSubscribesAndEventsReachTheSinkAsTerminating()
    {
        var source = new FakeEvent();
        var sink = new Sink();
        var relay = new PlatformHookRelay(source);
        relay.Attach(sink, BugseeExceptionHandlers.Platform);
        var ex = new InvalidOperationException();
        source.Handler!(ex);
        Assert.Equal((ex, true), Assert.Single(sink.Platform));
    }

    [Fact]
    public void WithoutThePlatformFlagNothingIsSubscribed()
    {
        var source = new FakeEvent();
        new PlatformHookRelay(source).Attach(new Sink(), BugseeExceptionHandlers.AppDomain | BugseeExceptionHandlers.UnobservedTask);
        Assert.Equal(0, source.Subscribes);
    }

    [Fact]
    public void DetachUnsubscribesAndLaterEventsAreNotForwarded()
    {
        var source = new FakeEvent();
        var sink = new Sink();
        var relay = new PlatformHookRelay(source);
        relay.Attach(sink, BugseeExceptionHandlers.Platform);
        var handler = source.Handler!;
        relay.Detach();
        Assert.Equal(1, source.Unsubscribes);
        handler(new InvalidOperationException());
        Assert.Empty(sink.Platform);
    }

    [Fact]
    public void AttachingAgainReplacesTheSubscription()
    {
        var source = new FakeEvent();
        var relay = new PlatformHookRelay(source);
        relay.Attach(new Sink(), BugseeExceptionHandlers.Platform);
        relay.Attach(new Sink(), BugseeExceptionHandlers.Platform);
        Assert.Equal(2, source.Subscribes);
        Assert.Equal(1, source.Unsubscribes);
    }

    [Fact]
    public void DetachWithoutAttachIsHarmless()
    {
        var source = new FakeEvent();
        new PlatformHookRelay(source).Detach();
        Assert.Equal(0, source.Unsubscribes);
    }

    [Fact]
    public void ASinkThatThrowsNeverUnwindsIntoThePlatform()
    {
        var source = new FakeEvent();
        var sink = new Sink { Throw = true };
        new PlatformHookRelay(source).Attach(sink, BugseeExceptionHandlers.Platform);
        using var captured = BugseePlugin.Internal.Facade.Core.FacadeDiagnostics.Capture();
        source.Handler!(new InvalidOperationException());
        Assert.DoesNotContain("SECRET-VALUE-123", string.Join("\n", captured.Messages));
    }
}
