using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Adapters.Droid;
using BugseePlugin.Internal.Adapters.Ios;
using Xunit;

namespace BugseePlugin.Tests.Facade.ViewHierarchy;

/// <summary>
/// The iOS router must stop always answering nil (design maui-vh-design 4.2): "vh" goes to the managed source INLINE
/// (the SDK asks on main and times the request itself, the glue has no timer), the reply is delivered exactly once.
/// </summary>
public class IosRouterViewHierarchyTests
{
    private sealed class Source : IViewHierarchySource
    {
        public Action<Action<string?>>? Behavior;
        public int Calls;

        public void Capture(Action<string?> reply)
        {
            Calls++;
            Behavior?.Invoke(reply);
        }
    }

    [Fact]
    public void AnInlineSourceAnswerIsDeliveredBeforeHandleReturns()
    {
        var source = new Source { Behavior = r => r("{\"class_name\":\"X\"}") };
        var router = new IosDataRequestRouter(() => source);
        var replies = new List<string?>();
        router.Handle("vh", replies.Add);
        Assert.Equal(new string?[] { "{\"class_name\":\"X\"}" }, replies);
        Assert.Equal(1, source.Calls);
    }

    [Fact]
    public void ASecondReplyFromTheSourceIsIgnored()
    {
        var source = new Source { Behavior = r => { r("first"); r("second"); r(null); } };
        var router = new IosDataRequestRouter(() => source);
        var replies = new List<string?>();
        router.Handle("vh", replies.Add);
        Assert.Equal(new string?[] { "first" }, replies);
    }

    [Fact]
    public void AThrowingSourceAnswersNullOnce()
    {
        var source = new Source { Behavior = _ => throw new InvalidOperationException("SECRET view text") };
        var router = new IosDataRequestRouter(() => source);
        var replies = new List<string?>();
        router.Handle("vh", replies.Add);
        Assert.Equal(new string?[] { null }, replies);
    }

    [Fact]
    public void ASourceThatRepliedAndThenThrewIsNotAnsweredTwice()
    {
        var source = new Source { Behavior = r => { r("answer"); throw new InvalidOperationException("x"); } };
        var router = new IosDataRequestRouter(() => source);
        var replies = new List<string?>();
        router.Handle("vh", replies.Add);
        Assert.Equal(new string?[] { "answer" }, replies);
    }

    [Fact]
    public void NoSourceRegisteredAnswersNullInline()
    {
        var router = new IosDataRequestRouter(() => null);
        var replies = new List<string?>();
        router.Handle("vh", replies.Add);
        Assert.Equal(new string?[] { null }, replies);
    }

    [Fact]
    public void ASourceFactoryThatThrowsAnswersNull()
    {
        var router = new IosDataRequestRouter(() => throw new InvalidOperationException("x"));
        var replies = new List<string?>();
        router.Handle("vh", replies.Add);
        Assert.Equal(new string?[] { null }, replies);
    }

    [Theory]
    [InlineData("other")]
    [InlineData("VH")]
    [InlineData("")]
    [InlineData(null)]
    public void AnUnknownTypeNeverAsksTheSource(string? type)
    {
        var source = new Source { Behavior = r => r("never") };
        var router = new IosDataRequestRouter(() => source);
        var replies = new List<string?>();
        router.Handle(type, replies.Add);
        Assert.Equal(new string?[] { null }, replies);
        Assert.Equal(0, source.Calls);
        Assert.Equal(1, router.UnknownRequestCount);
    }

    [Fact]
    public void ASourceThatAnswersLaterIsForwardedOnceAndNothingIsInventedMeanwhile()
    {
        Action<string?>? late = null;
        var source = new Source { Behavior = r => late = r };
        var router = new IosDataRequestRouter(() => source);
        var replies = new List<string?>();
        router.Handle("vh", replies.Add);
        Assert.Empty(replies); // iOS times the request itself: this router arms no timer and invents no answer
        late!("later");
        late("again");
        Assert.Equal(new string?[] { "later" }, replies);
    }

    [Fact]
    public void ACallbackThatThrowsNeverUnwindsIntoTheSdk()
    {
        var source = new Source { Behavior = r => r("x") };
        new IosDataRequestRouter(() => source).Handle("vh", _ => throw new InvalidOperationException("x"));
    }

    [Fact]
    public void ViewHierarchyRequestsAreCountedWhetherOrNotASourceAnswers()
    {
        var router = new IosDataRequestRouter(() => new Source { Behavior = r => r("x") });
        router.Handle("vh", _ => { });
        Assert.Equal(1, router.ViewHierarchyRequestCount);
    }
}
