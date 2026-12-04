using System;
using System.Collections.Generic;
using System.Linq;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.ViewHierarchy;
using Xunit;

namespace BugseePlugin.Tests.Facade.ViewHierarchy;

/// <summary>
/// Design 6.2 and 6.3: the source answers the SDK synchronously on main, once, behind the gates (main thread, blackout,
/// provider), and nothing it does can throw into the SDK.
/// </summary>
public class ManagedTreeSourceTests
{
    private sealed class Rig
    {
        public FakeHost Host { get; } = new();
        public FakeProbe Probe { get; } = new();
        public FakeSecure Secure { get; } = new();
        public FakeClock Clock { get; } = new();
        public FakeProvider? Provider { get; set; } = new FakeProvider(WalkHarness.Window(new FakeNode("Button")));
        public Func<IBugseeViewHierarchyProvider?>? ProviderFactory { get; set; }

        public ManagedTreeSource Source() =>
            new(ProviderFactory ?? (() => Provider), Host, Probe, Secure, Clock);

        public List<string?> Capture(ManagedTreeSource? source = null)
        {
            var replies = new List<string?>();
            (source ?? Source()).Capture(replies.Add);
            return replies;
        }
    }

    [Fact]
    public void OnMainWithAProviderTheReplyIsThePayloadAndItIsGivenBeforeCaptureReturns()
    {
        var rig = new Rig();
        var replies = rig.Capture();
        var json = Assert.Single(replies);
        Assert.NotNull(json);
        Assert.Contains("\"class_name\":\"Button\"", json);
    }

    [Fact]
    public void OffMainTheAnswerIsNullAndNothingIsWalkedOrProbed()
    {
        var rig = new Rig();
        rig.Host.OnMain = false;
        Assert.Equal(new string?[] { null }, rig.Capture());
        Assert.Equal(0, rig.Probe.Calls);
    }

    [Theory]
    [InlineData("blackout")]
    [InlineData("blackout-read-throws")]
    [InlineData("main-read-throws")]
    public void ABlackoutOrAGateThatCannotBeReadAnswersNullBeforeTheWalk(string gate)
    {
        var rig = new Rig();
        rig.Host.Blackout = gate == "blackout";
        rig.Host.ThrowOnBlackout = gate == "blackout-read-throws";
        rig.Host.ThrowOnMain = gate == "main-read-throws";
        Assert.Equal(new string?[] { null }, rig.Capture());
        Assert.Equal(0, rig.Probe.Calls);
    }

    [Fact]
    public void NoProviderOrAProviderLookupThatThrowsAnswersNull()
    {
        using var log = FacadeDiagnostics.Capture();
        var none = new Rig { Provider = null };
        Assert.Equal(new string?[] { null }, none.Capture());
        Assert.Empty(log.Messages); // no provider is the normal state, not a fault
        var broken = new Rig { ProviderFactory = () => throw new InvalidOperationException("SECRET") };
        Assert.Equal(new string?[] { null }, broken.Capture());
    }

    [Fact]
    public void AProbeThatThrowsAnswersNullAndNamesOnlyTheExceptionClass()
    {
        using var log = FacadeDiagnostics.Capture();
        var rig = new Rig();
        rig.Probe.Throw = true;
        Assert.Equal(new string?[] { null }, rig.Capture());
        var line = Assert.Single(log.Messages);
        Assert.Contains("InvalidOperationException", line);
        Assert.DoesNotContain("SECRET", line);
    }

    [Fact]
    public void AProviderThatThrowsInGetRootsAnswersNull()
    {
        var rig = new Rig { Provider = new FakeProvider(WalkHarness.Window()) { ThrowOnRoots = true } };
        Assert.Equal(new string?[] { null }, rig.Capture());
    }

    [Fact]
    public void ABrokenClockStillAnswersNullOnce()
    {
        var replies = new List<string?>();
        var source = new ManagedTreeSource(() => new FakeProvider(WalkHarness.Window()), new FakeHost(), new FakeProbe(), new FakeSecure(), new ThrowingClock());
        source.Capture(replies.Add);
        Assert.Equal(new string?[] { null }, replies);
    }

    private sealed class ThrowingClock : IWalkClock
    {
        public double NowMs => throw new InvalidOperationException("SECRET");
    }

    [Fact]
    public void NothingToReportAnswersNullOnce()
    {
        var rig = new Rig { Provider = new FakeProvider() };
        Assert.Equal(new string?[] { null }, rig.Capture());
    }

    [Fact]
    public void ACallbackThatThrowsNeverUnwindsIntoTheSdkAndIsCalledOnce()
    {
        var rig = new Rig();
        var calls = 0;
        rig.Source().Capture(_ =>
        {
            calls++;
            throw new InvalidOperationException("x");
        });
        Assert.Equal(1, calls);
    }

    [Fact]
    public void ANullCallbackIsIgnored()
    {
        new Rig().Source().Capture(null!);
    }

    [Fact]
    public void EachCaptureIsIndependent()
    {
        var rig = new Rig();
        var source = rig.Source();
        var first = rig.Capture(source).Single();
        rig.Provider = new FakeProvider(WalkHarness.Window(new FakeNode("Other")));
        var second = rig.Capture(source).Single();
        Assert.Contains("Button", first);
        Assert.Contains("Other", second);
        Assert.DoesNotContain("Button", second);
    }

    [Fact]
    public void MembersThatThrewAreReportedOnceForTheDeveloperByNameOnly()
    {
        using var log = FacadeDiagnostics.Capture();
        var rig = new Rig { Provider = new FakeProvider(WalkHarness.Window(new FakeNode("A").ThrowOn("StyleId", "AutomationId"))) };
        var source = rig.Source();
        rig.Capture(source);
        rig.Capture(source);
        var line = Assert.Single(log.Messages);
        Assert.Contains("AutomationId", line);
        Assert.Contains("StyleId", line);
        Assert.DoesNotContain("SECRET", line);
    }

    [Fact]
    public void ACleanWalkSaysNothing()
    {
        using var log = FacadeDiagnostics.Capture();
        new Rig().Capture();
        Assert.Empty(log.Messages);
    }

    [Fact]
    public void TheDefaultClockMovesForwardInMilliseconds()
    {
        var clock = new StopwatchWalkClock();
        var a = clock.NowMs;
        System.Threading.Thread.Sleep(30);
        var b = clock.NowMs;
        Assert.InRange(b - a, 20, 2000);
    }
}
