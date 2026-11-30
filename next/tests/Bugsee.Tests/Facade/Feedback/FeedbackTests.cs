using System;
using System.Collections.Generic;
using System.Linq;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Feedback;
using BugseePlugin.Internal.Safety;
using BugseePlugin.Tests.Facade.Core;
using Xunit;

namespace BugseePlugin.Tests.Facade.Feedback;

internal sealed class FakeFeedbackExtension : IFeedbackExtension
{
    public List<string> Calls { get; } = new();
    public IFeedbackListener? Listener { get; private set; }
    public bool Throw { get; set; }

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

    public void SetListener(IFeedbackListener? listener)
    {
        Calls.Add("SetListener " + (listener == null ? "null" : "hub"));
        Listener = listener;
        if (Throw) throw new InvalidOperationException("SECRET-NATIVE");
    }
}

/// <summary>I1 (facade plan 2.I): the feedback members forward to the extension the separate package registers, in any order.</summary>
public class FeedbackTests
{
    private static IDisposable Use(NativePlatform? platform, FeedbackHub hub) =>
        FacadeRuntime.Override(new FacadeRuntime(new FakeNativeCore(platform)).UseFeedback(hub));

    [Fact]
    public void ShowForwardsToTheRegisteredExtensionOnBothPlatforms()
    {
        foreach (var platform in new[] { NativePlatform.Android, NativePlatform.Ios })
        {
            var hub = new FeedbackHub();
            var ext = new FakeFeedbackExtension();
            hub.Register(ext);
            using (Use(platform, hub))
            {
                Bugsee.ShowFeedbackUI();
                Bugsee.GetInstance().ShowFeedbackUI();
            }
            Assert.Equal(2, ext.Calls.Count(c => c == "Show"));
        }
    }

    [Fact]
    public void WithoutThePackageShowDoesNothingAndSaysSoOnce()
    {
        using var log = FacadeDiagnostics.Capture();
        var hub = new FeedbackHub();
        using (Use(NativePlatform.Android, hub))
        {
            Bugsee.ShowFeedbackUI();
            Bugsee.ShowFeedbackUI();
        }
        var line = Assert.Single(log.Messages);
        Assert.Contains("Bugsee.Feedback", line);
    }

    [Fact]
    public void WithoutANativeSdkShowIsDroppedAndTheExtensionIsNeverCalled()
    {
        using var log = FacadeDiagnostics.Capture();
        var hub = new FeedbackHub();
        var ext = new FakeFeedbackExtension();
        hub.Register(ext);
        using (Use(null, hub))
        {
            Bugsee.ShowFeedbackUI();
        }
        Assert.DoesNotContain("Show", ext.Calls);
        var line = Assert.Single(log.Messages);
        Assert.Contains("no native Bugsee SDK", line);
    }

    [Fact]
    public void TheGreetingIsForwardedAndNullClearsIt()
    {
        var hub = new FeedbackHub();
        var ext = new FakeFeedbackExtension();
        hub.Register(ext);
        ext.Calls.Clear();
        using (Use(NativePlatform.Ios, hub))
        {
            Bugsee.SetFeedbackGreetingMessage("Hi there");
            Bugsee.GetInstance().SetFeedbackGreetingMessage(null);
        }
        Assert.Equal(new[] { "SetGreeting Hi there", "SetGreeting null" }, ext.Calls);
    }

    [Fact]
    public void AGreetingSetBeforeThePackageRegistersIsAppliedWhenItDoes()
    {
        var hub = new FeedbackHub();
        using (Use(NativePlatform.Android, hub))
        {
            Bugsee.SetFeedbackGreetingMessage("Early");
        }
        var ext = new FakeFeedbackExtension();
        hub.Register(ext);
        Assert.Equal(new[] { "SetGreeting Early", "SetListener hub" }, ext.Calls);
    }

    [Fact]
    public void AGreetingNeverSetIsNotSentOnRegistration()
    {
        var hub = new FeedbackHub();
        var ext = new FakeFeedbackExtension();
        hub.Register(ext);
        Assert.Equal(new[] { "SetListener hub" }, ext.Calls);
    }

    [Fact]
    public void TheHubIsTheOnlyListenerTheExtensionGetsAndReplacingTheExtensionDetachesTheOldOne()
    {
        var hub = new FeedbackHub();
        var first = new FakeFeedbackExtension();
        var second = new FakeFeedbackExtension();
        hub.Register(first);
        hub.Register(second);
        Assert.Null(first.Listener);
        Assert.Same(hub, second.Listener);
        hub.Register(null);
        Assert.Null(second.Listener);
        Assert.Null(hub.Extension);
    }

    [Fact]
    public void ReregisteringTheSameExtensionDoesNotDetachItFirst()
    {
        var hub = new FeedbackHub();
        var ext = new FakeFeedbackExtension();
        hub.Register(ext);
        hub.Register(ext);
        Assert.Same(hub, ext.Listener);
        Assert.DoesNotContain("SetListener null", ext.Calls);
    }

    [Fact]
    public void NewMessagesReachTheHandlerAsACopyAndNullElementsAreDropped()
    {
        var hub = new FeedbackHub();
        var ext = new FakeFeedbackExtension();
        hub.Register(ext);
        string[]? got = null;
        using (Use(NativePlatform.Android, hub))
        {
            Bugsee.SetNewFeedbackMessagesHandler(m => got = m);
        }
        var source = new List<string?> { "one", null, "two" };
        ext.Listener!.OnMessagesReceived(source);
        Assert.Equal(new[] { "one", "two" }, got);
        source.Clear();
        Assert.Equal(2, got!.Length);
    }

    [Fact]
    public void EmptyOrNullMessageListsDoNotCallTheHandler()
    {
        var hub = new FeedbackHub();
        var calls = 0;
        hub.SetHandler(_ => calls++);
        hub.OnMessagesReceived(null);
        hub.OnMessagesReceived(new List<string?>());
        hub.OnMessagesReceived(new List<string?> { null });
        Assert.Equal(0, calls);
    }

    [Fact]
    public void ARemovedHandlerStopsReceivingAndAHandlerSetBeforeRegistrationWorksAfterIt()
    {
        var hub = new FeedbackHub();
        var calls = new List<string>();
        using (Use(NativePlatform.Android, hub))
        {
            Bugsee.SetNewFeedbackMessagesHandler(m => calls.Add(m[0]));
        }
        var ext = new FakeFeedbackExtension();
        hub.Register(ext);
        ext.Listener!.OnMessagesReceived(new List<string?> { "a" });
        using (Use(NativePlatform.Android, hub))
        {
            Bugsee.GetInstance().SetNewFeedbackMessagesHandler(null);
        }
        ext.Listener!.OnMessagesReceived(new List<string?> { "b" });
        Assert.Equal(new[] { "a" }, calls);
    }

    [Fact]
    public void AHandlerThatThrowsIsContainedAndNamesOnlyTheExceptionClass()
    {
        using var log = FacadeDiagnostics.Capture();
        var hub = new FeedbackHub();
        hub.SetHandler(_ => throw new InvalidOperationException("SECRET message text"));
        hub.OnMessagesReceived(new List<string?> { "hello" });
        var line = Assert.Single(log.Messages);
        Assert.Contains("InvalidOperationException", line);
        Assert.DoesNotContain("SECRET", line);
        Assert.DoesNotContain("hello", line);
    }

    [Fact]
    public void SentMessagesAreRaisedToInternalSubscribersWhoseFailuresAreContained()
    {
        var hub = new FeedbackHub();
        var seen = new List<string>();
        hub.MessageSent += m => throw new InvalidOperationException("x");
        hub.MessageSent += seen.Add;
        hub.OnMessageSent("typed by the user");
        hub.OnMessageSent(null);
        Assert.Equal(new[] { "typed by the user" }, seen);
    }

    [Fact]
    public void AnExtensionThatThrowsNeverReachesTheApp()
    {
        using var log = FacadeDiagnostics.Capture();
        var hub = new FeedbackHub();
        var ext = new FakeFeedbackExtension { Throw = true };
        hub.Register(ext);
        using (Use(NativePlatform.Android, hub))
        {
            Bugsee.ShowFeedbackUI();
            Bugsee.SetFeedbackGreetingMessage("x");
        }
        Assert.NotEmpty(log.Messages);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
        Assert.All(log.Messages, m => Assert.Contains("InvalidOperationException", m));
    }

    [Fact]
    public void AGreetingThatWasClearedIsAppliedAsAClearToALaterExtension()
    {
        var hub = new FeedbackHub();
        hub.SetGreeting("x");
        hub.SetGreeting(null);
        var ext = new FakeFeedbackExtension();
        hub.Register(ext);
        Assert.Equal(new[] { "SetGreeting null", "SetListener hub" }, ext.Calls);
    }

    [Fact]
    public void TheHubItselfContainsAnExtensionThatThrows()
    {
        using var log = FacadeDiagnostics.Capture();
        var hub = new FeedbackHub();
        hub.Register(new FakeFeedbackExtension { Throw = true });
        Assert.True(hub.Show());
        hub.SetGreeting("x");
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Fact]
    public void RegistrationNeverThrowsEvenIfTheExtensionDoes()
    {
        var hub = new FeedbackHub();
        hub.Register(new FakeFeedbackExtension { Throw = true });
        Assert.NotNull(hub.Extension);
    }

    [Fact]
    public void ValuesSetWithoutANativeSdkAreKeptSoTheyApplyIfAnExtensionAppearsLater()
    {
        var hub = new FeedbackHub();
        using (Use(null, hub))
        {
            Bugsee.SetFeedbackGreetingMessage("kept");
        }
        var ext = new FakeFeedbackExtension();
        hub.Register(ext);
        Assert.Contains("SetGreeting kept", ext.Calls);
    }

    [Fact]
    public void EachRuntimeHasItsOwnHub()
    {
        var a = new FacadeRuntime(new FakeNativeCore(null));
        var b = new FacadeRuntime(new FakeNativeCore(null));
        Assert.NotSame(a.Feedback, b.Feedback);
        Assert.Same(a.Feedback, a.Feedback);
    }
}
