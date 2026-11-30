using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Exceptions;
using Xunit;

namespace BugseePlugin.Tests.Facade.Exceptions;

/// <summary>The one place that touches the runtime events.</summary>
public class ClrExceptionHooksTests
{
    private sealed class RecordingSink : IExceptionHookSink
    {
        public List<(object? Obj, bool Terminating)> AppDomainEvents { get; } = new();

        public List<AggregateException> Unobserved { get; } = new();

        public List<(Exception Ex, bool Terminating)> Platform { get; } = new();

        public void OnAppDomainUnhandled(object? exceptionObject, bool isTerminating) { lock (AppDomainEvents) AppDomainEvents.Add((exceptionObject, isTerminating)); }

        public void OnUnobservedTask(AggregateException exception) { lock (Unobserved) Unobserved.Add(exception); }

        public void OnPlatformUnhandled(Exception exception, bool isTerminating) { lock (Platform) Platform.Add((exception, isTerminating)); }
    }

    [Fact]
    public void TheAppDomainEventIsForwardedWithItsTerminatingFlag()
    {
        var sink = new RecordingSink();
        var hooks = new ClrExceptionHooks();
        hooks.Attach(sink, BugseeExceptionHandlers.AppDomain);
        var ex = new InvalidOperationException();
        hooks.OnAppDomainEvent(this, new UnhandledExceptionEventArgs(ex, true));
        hooks.Detach();
        Assert.Equal((ex, true), Assert.Single(sink.AppDomainEvents));
    }

    [Fact]
    public void TheUnobservedTaskEventIsForwardedWithoutMarkingItObserved()
    {
        var sink = new RecordingSink();
        var hooks = new ClrExceptionHooks();
        hooks.Attach(sink, BugseeExceptionHandlers.UnobservedTask);
        var aggregate = new AggregateException(new InvalidOperationException());
        var args = new UnobservedTaskExceptionEventArgs(aggregate);
        hooks.OnUnobservedTaskEvent(this, args);
        hooks.Detach();
        Assert.Same(aggregate, Assert.Single(sink.Unobserved));
        Assert.False(args.Observed);
    }

    [Fact]
    public void AHandlerBeforeAttachOrAfterDetachForwardsNothing()
    {
        var sink = new RecordingSink();
        var hooks = new ClrExceptionHooks();
        hooks.OnAppDomainEvent(this, new UnhandledExceptionEventArgs(new Exception(), true));
        hooks.Attach(sink, BugseeExceptionHandlers.All);
        hooks.Detach();
        hooks.OnAppDomainEvent(this, new UnhandledExceptionEventArgs(new Exception(), true));
        Assert.Empty(sink.AppDomainEvents);
    }

    [Fact]
    public void ADetachWithNothingAttachedIsHarmless()
    {
        new ClrExceptionHooks().Detach();
    }

    [Fact]
    public void ThePlatformFlagGoesToThePlatformSourceAlone()
    {
        var platform = new FakeExceptionHooks();
        var hooks = new ClrExceptionHooks(platform);
        var sink = new RecordingSink();
        hooks.Attach(sink, BugseeExceptionHandlers.Platform | BugseeExceptionHandlers.AppDomain);
        Assert.Equal(BugseeExceptionHandlers.Platform, platform.Attached);
        hooks.Detach();
        Assert.Equal(1, platform.Detaches);
        hooks.Attach(sink, BugseeExceptionHandlers.AppDomain);
        Assert.Equal(BugseeExceptionHandlers.None, platform.Attached);
    }

    // The real runtime events are not raised here: TaskScheduler.UnobservedTaskException is process-wide, so a finalized
    // faulted task would also reach other tests that listen to it (Channel). The subscription itself is covered on device.

    [Fact]
    public void TheLibcTerminatorIsTheProcessTerminatorOfThePlatforms()
    {
        Assert.IsAssignableFrom<IProcessTerminator>(new LibcProcessTerminator());
    }
}
