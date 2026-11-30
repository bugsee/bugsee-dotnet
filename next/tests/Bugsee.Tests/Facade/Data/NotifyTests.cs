using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Core;
using Xunit;

namespace BugseePlugin.Tests.Facade.Data;

/// <summary>Plan C5: Notify. (C6, the notification-bar trigger, is an option owned by the options module; there is no push API.)</summary>
public class NotifyTests
{
    [Fact]
    public void ForwardsEveryArgumentAndReturnsNativesAnswer()
    {
        var fake = new FakeData();
        var fields = new Dictionary<string, string> { ["k"] = "v" };
        using (P3Runtime.With(fake))
        {
            Assert.True(Bugsee.Notify("t", "b", BugseeSeverityLevel.High, fields, true));
            var sent = fake.LastNotify!.Value;
            Assert.Equal(("t", "b", (BugseeSeverityLevel?)BugseeSeverityLevel.High, true), (sent.Title, sent.Body, sent.Severity, sent.Urgent));
            Assert.NotSame(fields, sent.Fields);
            fields["k"] = "changed";
            Assert.Equal("v", sent.Fields!["k"]);

            fake.Answer = false;
            Assert.False(Bugsee.Notify("t"));
        }
    }

    [Fact]
    public void OptionalArgumentsDefaultToNothing()
    {
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Assert.True(Bugsee.Notify("t"));
            var sent = fake.LastNotify!.Value;
            Assert.Equal(("t", (string?)null, (BugseeSeverityLevel?)null, (IReadOnlyDictionary<string, string>?)null, false), (sent.Title, sent.Body, sent.Severity, sent.Fields, sent.Urgent));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void AMissingTitleIsRejectedWithoutReachingNative(string? title)
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Assert.False(Bugsee.Notify(title!));
        }
        Assert.Empty(fake.Calls);
        Assert.Contains("'title'", Assert.Single(log.Messages));
    }

    [Fact]
    public void AnUndefinedSeverityIsRejectedWithoutReachingNative()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Assert.False(Bugsee.Notify("t", severity: (BugseeSeverityLevel)77));
        }
        Assert.Empty(fake.Calls);
        Assert.Contains("'severity'", Assert.Single(log.Messages));
    }

    [Fact]
    public void AFieldsDictionaryWithANullValueOrAnEmptyKeyIsRejected()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Assert.False(Bugsee.Notify("t", fields: new Dictionary<string, string> { ["k"] = null! }));
            Assert.False(Bugsee.Notify("t", fields: new Dictionary<string, string> { [""] = "v" }));
        }
        Assert.Empty(fake.Calls);
        Assert.All(log.Messages, m => Assert.Contains("'fields'", m));
        Assert.Equal(2, log.Messages.Count);
    }

    [Fact]
    public void FieldNamesThatCollideAfterSurrogateReplacementAreRejected()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Assert.False(Bugsee.Notify("t", fields: new Dictionary<string, string> { ["k\uD800"] = "1", ["k\uDC00"] = "2" }));
        }
        Assert.Empty(fake.Calls);
        Assert.Contains("'fields'", Assert.Single(log.Messages));
    }

    [Fact]
    public void ALoneSurrogateIsReplacedInTitleBodyAndFields()
    {
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Bugsee.Notify("t\uD800", "b\uDC00", fields: new Dictionary<string, string> { ["k\uD800"] = "v\uD800" });
            var sent = fake.LastNotify!.Value;
            Assert.Equal(("t�", "b�", "v�"), (sent.Title, sent.Body, sent.Fields!["k�"]));
        }
    }

    [Fact]
    public void ANativeFailureNeverReachesTheAppAndNeverLeaksItsText()
    {
        using var log = FacadeDiagnostics.Capture();
        using (P3Runtime.With(new FakeData { Throws = true }))
        {
            Assert.False(Bugsee.Notify("t"));
            Assert.False(Bugsee.GetInstance().Notify("t"));
        }
        Assert.Equal(2, log.Messages.Count);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Fact]
    public void WithoutANativeSdkItIsDropped()
    {
        using var log = FacadeDiagnostics.Capture();
        using (P3Runtime.With(platform: null))
        {
            Assert.False(Bugsee.Notify("t"));
        }
        Assert.Contains("no native Bugsee SDK", Assert.Single(log.Messages));
    }
}
