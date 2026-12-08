using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

public class AddedRectTrackerTests
{
    [Fact]
    public void Two_adds_then_two_removes_hand_back_both_rects_newest_first()
    {
        var t = new AddedRectTracker<string>();
        t.Added("a");
        t.Added("b");
        Assert.Equal(2, t.Count);
        Assert.Equal("b", t.TakeLast());
        Assert.Equal("a", t.TakeLast());
        Assert.Null(t.TakeLast());
        Assert.Equal(0, t.Count);
    }

    [Fact]
    public void Remove_on_empty_does_nothing()
    {
        Assert.Null(new AddedRectTracker<string>().TakeLast());
    }

    [Fact]
    public void Clear_forgets_every_added_rect()
    {
        var t = new AddedRectTracker<string>();
        t.Added("a");
        t.Added("b");
        t.Clear();
        Assert.Equal(0, t.Count);
        Assert.Null(t.TakeLast());
    }
}
