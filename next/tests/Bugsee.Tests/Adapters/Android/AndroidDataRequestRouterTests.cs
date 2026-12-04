using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Adapters.Droid;
using Xunit;

namespace BugseePlugin.Tests.Adapters.Android;

public class AndroidDataRequestRouterTests
{
    [Fact]
    public void ViewHierarchyWithNoSourceAnswersNullImmediately()
    {
        var h = new Harness(withViewHierarchy: false);
        var replies = new List<string?>();
        h.Core.RequestData("vh", replies.Add);
        Assert.Equal(new string?[] { null }, replies);
        Assert.Equal(0, h.Scheduler.PendingCount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("VH")]
    [InlineData("screenshot")]
    public void AnUnknownTypeAnswersNullAndNeverAsksTheSource(string? type)
    {
        var h = new Harness(withViewHierarchy: true);
        var replies = new List<string?>();
        h.Core.RequestData(type, replies.Add);
        Assert.Equal(new string?[] { null }, replies);
        Assert.Equal(0, h.ViewHierarchy.Calls);
    }

    [Fact]
    public void ASourceAnswerIsForwardedOnceAndTheDeadlineIsDisarmed()
    {
        var h = new Harness(withViewHierarchy: true);
        h.ViewHierarchy.Behavior = reply => reply("{\"tree\":1}");
        var replies = new List<string?>();
        h.Core.RequestData("vh", replies.Add);
        h.Scheduler.FireAll();
        Assert.Equal(new string?[] { "{\"tree\":1}" }, replies);
    }

    [Fact]
    public void ASilentSourceIsAnsweredNullByTheDeadlineAndALateAnswerIsDropped()
    {
        var h = new Harness(withViewHierarchy: true);
        Action<string?>? late = null;
        h.ViewHierarchy.Behavior = reply => late = reply;
        var replies = new List<string?>();
        h.Core.RequestData("vh", replies.Add);
        Assert.Empty(replies); // the main thread is not blocked and nothing was invented yet
        h.Scheduler.FireAll();
        late!("too late");
        Assert.Equal(new string?[] { null }, replies);
    }

    [Fact]
    public void TheDeadlineLandsInsideTheSdkBudget()
    {
        var h = new Harness(withViewHierarchy: true);
        h.ViewHierarchy.Behavior = _ => { };
        h.Core.RequestData("vh", _ => { });
        Assert.NotNull(h.Scheduler.LastDelay);
        Assert.True(h.Scheduler.LastDelay < TimeSpan.FromMilliseconds(AndroidDataRequestRouter.BudgetMillis));
        Assert.True(h.Scheduler.LastDelay > TimeSpan.Zero);
    }

    [Fact]
    public void AThrowingSourceAnswersNullOnce()
    {
        var h = new Harness(withViewHierarchy: true);
        h.ViewHierarchy.Behavior = _ => throw new InvalidOperationException("secret view text");
        var replies = new List<string?>();
        h.Core.RequestData("vh", replies.Add);
        h.Scheduler.FireAll();
        Assert.Equal(new string?[] { null }, replies);
    }

    [Fact]
    public void ADoubleReplyFromTheSourceIsDropped()
    {
        var h = new Harness(withViewHierarchy: true);
        h.ViewHierarchy.Behavior = reply => { reply("a"); reply("b"); };
        var replies = new List<string?>();
        h.Core.RequestData("vh", replies.Add);
        Assert.Equal(new string?[] { "a" }, replies);
    }

    [Fact]
    public void AThrowingReplyCallbackDoesNotEscape()
    {
        var h = new Harness(withViewHierarchy: false);
        h.Core.RequestData("vh", _ => throw new InvalidOperationException("native"));
    }
}
