using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Tests.Facade.Performance;
using BugseePlugin.Tests.Facade.Privacy;
using Xunit;

namespace BugseePlugin.Tests.Facade.Data;

/// <summary>
/// Design rule 3 for the P3 members with VALID arguments (the generic sweep passes nulls, which most members reject before
/// reaching a seam): every seam throws on every call; nothing may escape, no returned object may throw, and no warning may carry
/// the native text.
/// </summary>
public class ThrowingNativeSweepTests
{
    private static void Exercise(IBugsee api)
    {
#pragma warning disable CS0618
        api.Email = "e";
        _ = api.Email;
        api.Pause();
        api.Resume();
#pragma warning restore CS0618
        api.SetUserIdentifier("u");
        _ = api.GetUserIdentifier();
        api.ClearUserIdentifier();
        api.SetAttribute("k", "v");
        _ = api.GetAttribute("k");
        api.GetAttribute<int>("k", out _);
        _ = api.GetAllAttributes();
        api.ClearAttribute("k");
        api.ClearAllAttributes();
        api.Event("e", new Dictionary<string, object?> { ["a"] = 1 });
        api.Trace("t", 1);
        api.Log("l");
        api.AddBreadcrumb(new BugseeBreadcrumb("m"));
        api.Notify("t", "b", BugseeSeverityLevel.High, new Dictionary<string, string> { ["k"] = "v" }, true);
        api.StartBlackout();
        _ = api.IsBlackout;
        api.EndBlackout();
        var rect = new BugseeSecureRect(1, 1, 5, 5);
        api.AddSecureRect(rect);
        _ = api.GetAllSecureRects();
        api.RemoveSecureRect(rect);
        api.RemoveAllSecureRects();

        var tx = api.StartTransaction("t", "o", new Dictionary<string, object> { ["k"] = 1 });
        var span = api.StartSpan("s", "d");
        _ = api.GetActiveSpan();
        var child = span.StartChild("c");
        child.SetName("n").SetDescription("d").SetAttribute("k", 1).SetStatus(BugseeSpanStatus.Ok);
        child.Finish(BugseeSpanStatus.Error);
        span.Dispose();
        tx.Finish();
        _ = tx.IsFinished;
    }

    [Fact]
    public void EveryMemberSurvivesSeamsThatThrowOnEveryCallInBothForms()
    {
        using var log = FacadeDiagnostics.Capture();
        var data = new FakeData { Throws = true };
        var privacy = new FakePrivacy { Throws = true };
        var performance = new FakePerformance { Throws = true };
        using (P3Runtime.With(data, privacy: privacy, performance: performance))
        {
            Exercise(Bugsee.GetInstance());
            Assert.NotEmpty(data.Calls);
            Assert.NotEmpty(privacy.Calls);
            Assert.NotEmpty(performance.Calls);
        }
        Assert.NotEmpty(log.Messages);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Fact]
    public void TheSameCallsAgainstWorkingFakesAndTheNeutralPlatformRaiseNothingEither()
    {
        using var log = FacadeDiagnostics.Capture();
        using (P3Runtime.With(new FakeData(), privacy: new FakePrivacy(), performance: new FakePerformance()))
        {
            Exercise(Bugsee.GetInstance());
        }
        using (P3Runtime.With(platform: null))
        {
            Exercise(Bugsee.GetInstance());
        }
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }
}
