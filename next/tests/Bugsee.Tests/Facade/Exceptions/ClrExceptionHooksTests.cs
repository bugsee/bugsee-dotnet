using System;
using System.Collections.Generic;
using System.Linq;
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

    private static int Subscribed(object owner)
    {
        var field = typeof(TaskScheduler).GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
            .Single(f => f.FieldType == typeof(EventHandler<UnobservedTaskExceptionEventArgs>));
        var current = (Delegate?)field.GetValue(null);
        return current == null ? 0 : current.GetInvocationList().Count(d => ReferenceEquals(d.Target, owner));
    }

    [Fact]
    public void ConcurrentAttachesLeaveNoHookBehindAfterDetach()
    {
        for (var round = 0; round < 200; round++)
        {
            var hooks = new ClrExceptionHooks();
            var sink = new RecordingSink();
            using var barrier = new System.Threading.Barrier(4);
            var threads = Enumerable.Range(0, 4).Select(_ => new System.Threading.Thread(() =>
            {
                barrier.SignalAndWait();
                hooks.Attach(sink, BugseeExceptionHandlers.UnobservedTask);
            })).ToList();
            threads.ForEach(t => t.Start());
            threads.ForEach(t => t.Join());
            hooks.Detach();
            var left = Subscribed(hooks);
            if (left != 0)
            {
                hooks.Detach();
            }
            Assert.Equal(0, left);
        }
    }
}
