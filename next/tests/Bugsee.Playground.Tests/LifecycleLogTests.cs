using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

public class LifecycleLogTests
{
    [Fact]
    public void Entries_are_newest_first_and_stamped_by_the_clock()
    {
        var t = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var log = new LifecycleLog(5, () => t);
        log.Add("Launching");
        t = t.AddSeconds(2);
        log.Add("Launched");
        Assert.Equal(new[] { "Launched", "Launching" }, log.Entries.Select(e => e.Text));
        Assert.Equal(t, log.Entries[0].At);
    }

    [Fact]
    public void The_oldest_entry_is_dropped_beyond_capacity()
    {
        var log = new LifecycleLog(3);
        for (var i = 1; i <= 5; i++)
        {
            log.Add("e" + i);
        }
        Assert.Equal(3, log.Count);
        Assert.Equal(new[] { "e5", "e4", "e3" }, log.Entries.Select(e => e.Text));
    }

    [Fact]
    public void Changed_fires_on_add_and_clear()
    {
        var log = new LifecycleLog();
        var n = 0;
        log.Changed += (_, _) => n++;
        log.Add("x");
        log.Clear();
        Assert.Equal(2, n);
        Assert.Equal(0, log.Count);
    }

    [Fact]
    public void A_capacity_below_one_is_rejected() => Assert.Throws<ArgumentOutOfRangeException>(() => new LifecycleLog(0));
}
