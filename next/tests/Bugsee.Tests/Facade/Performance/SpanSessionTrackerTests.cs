using BugseePlugin.Internal.Facade.Performance;
using BugseePlugin.Internal.Lifecycle;
using Xunit;

namespace BugseePlugin.Tests.Facade.Performance;

public class SpanSessionTrackerTests
{
    private static LifecycleEvent Event(string name) => LifecycleDispatcher.Classify(LifecycleEventNames.Prefix + name, null);

    [Fact]
    public void AStopMovesToANewSessionSoOlderSpansAreInert()
    {
        var tracker = new SpanSessionTracker();
        var first = tracker.Current;
        tracker.OnLifecycle(Event(LifecycleEventNames.Stopped));
        Assert.NotEqual(first, tracker.Current);
        var second = tracker.Current;
        tracker.OnLifecycle(Event(LifecycleEventNames.Stopped));
        Assert.NotEqual(second, tracker.Current);
        Assert.NotEqual(first, tracker.Current);
    }

    [Theory]
    [InlineData(LifecycleEventNames.Launching)]
    [InlineData(LifecycleEventNames.Launched)]
    [InlineData(LifecycleEventNames.Stopping)]
    [InlineData(LifecycleEventNames.BlackoutStarted)]
    [InlineData(LifecycleEventNames.AfterReportShown)]
    public void OtherEventsKeepTheSession(string name)
    {
        var tracker = new SpanSessionTracker();
        var before = tracker.Current;
        tracker.OnLifecycle(Event(name));
        Assert.Equal(before, tracker.Current);
    }

    [Fact]
    public void ANullEventKeepsTheSessionAndDoesNotThrow()
    {
        var tracker = new SpanSessionTracker();
        var before = tracker.Current;
        tracker.OnLifecycle(null!);
        Assert.Equal(before, tracker.Current);
    }

    [Fact]
    public void ConcurrentStopsAreAllCounted()
    {
        var tracker = new SpanSessionTracker();
        var before = tracker.Current;
        System.Threading.Tasks.Parallel.For(0, 1000, _ => tracker.OnLifecycle(Event(LifecycleEventNames.Stopped)));
        Assert.Equal(before + 1000, tracker.Current);
    }
}
