using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Data;
using Xunit;

namespace BugseePlugin.Tests.Facade.Data;

/// <summary>Plan C4: AddBreadcrumb; levels cross by name.</summary>
public class BreadcrumbTests
{
    [Fact]
    public void EveryLevelHasTheSharedLowercaseWireName()
    {
        Assert.Equal("debug", BreadcrumbLevelNames.ToName(BreadcrumbLevel.Debug));
        Assert.Equal("info", BreadcrumbLevelNames.ToName(BreadcrumbLevel.Info));
        Assert.Equal("warning", BreadcrumbLevelNames.ToName(BreadcrumbLevel.Warning));
        Assert.Equal("error", BreadcrumbLevelNames.ToName(BreadcrumbLevel.Error));
        Assert.Equal("fatal", BreadcrumbLevelNames.ToName(BreadcrumbLevel.Fatal));
    }

    [Fact]
    public void TheNamesAreExactlyTheChannelsManagedNamesSoTheTwoTablesCannotDrift()
    {
        var mine = new List<string>();
        foreach (var level in Enum.GetValues<BreadcrumbLevel>())
        {
            mine.Add(BreadcrumbLevelNames.ToName(level)!);
        }
        Assert.Equal(BreadcrumbLevelTable.ManagedNames, mine);
    }

    [Theory]
    [InlineData((BreadcrumbLevel)(-1))]
    [InlineData((BreadcrumbLevel)5)]
    public void AnUndefinedLevelHasNoName(BreadcrumbLevel level)
    {
        Assert.Null(BreadcrumbLevelNames.ToName(level));
    }

    [Fact]
    public void ANewBreadcrumbDefaultsToInfoAndTheConstructorSetsTheFields()
    {
        Assert.Equal(BreadcrumbLevel.Info, new BugseeBreadcrumb().Level);
        var data = new Dictionary<string, object?>();
        var crumb = new BugseeBreadcrumb("opened", "nav", BreadcrumbLevel.Warning, data);
        Assert.Equal(("opened", "nav", BreadcrumbLevel.Warning), (crumb.Message, crumb.Category, crumb.Level));
        Assert.Same(data, crumb.Data);
    }

    [Fact]
    public void AddForwardsCategoryMessageLevelNameAndACopyOfTheData()
    {
        var fake = new FakeData();
        var data = new Dictionary<string, object?> { ["screen"] = "home" };
        using (P3Runtime.With(fake))
        {
            Assert.True(Bugsee.AddBreadcrumb(new BugseeBreadcrumb("tapped", "ui", BreadcrumbLevel.Error, data)));
            var sent = fake.LastBreadcrumb!.Value;
            Assert.Equal(("ui", "tapped", "error"), (sent.Category, sent.Message, sent.Level));
            Assert.NotSame(data, sent.Data);
            data["screen"] = "changed";
            Assert.Equal("home", sent.Data!["screen"]);
        }
    }

    [Fact]
    public void ANullCategoryBecomesEmptyAndNoDataStaysNull()
    {
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Assert.True(Bugsee.AddBreadcrumb(new BugseeBreadcrumb { Message = "m" }));
            var sent = fake.LastBreadcrumb!.Value;
            Assert.Equal(string.Empty, sent.Category);
            Assert.Equal("info", sent.Level);
            Assert.Null(sent.Data);
        }
    }

    [Fact]
    public void ReturnsNativesAnswer()
    {
        var fake = new FakeData { Answer = false };
        using (P3Runtime.With(fake))
        {
            Assert.False(Bugsee.AddBreadcrumb(new BugseeBreadcrumb("m")));
        }
    }

    [Fact]
    public void ANullBreadcrumbAMissingMessageAnUndefinedLevelOrBadDataAreRejectedWithoutReachingNative()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Assert.False(Bugsee.AddBreadcrumb(null!));
            Assert.False(Bugsee.AddBreadcrumb(new BugseeBreadcrumb()));
            Assert.False(Bugsee.AddBreadcrumb(new BugseeBreadcrumb("m", level: (BreadcrumbLevel)42)));
            Assert.False(Bugsee.AddBreadcrumb(new BugseeBreadcrumb("m", data: new Dictionary<string, object?> { ["x"] = double.NaN })));
        }
        Assert.Empty(fake.Calls);
        Assert.Equal(4, log.Messages.Count);
        Assert.All(log.Messages, m => Assert.Contains("'crumb'", m));
    }

    [Fact]
    public void ALoneSurrogateIsReplacedInCategoryAndMessage()
    {
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Bugsee.AddBreadcrumb(new BugseeBreadcrumb("m\uD800", "c\uDC00"));
            Assert.Equal(("c�", "m�"), (fake.LastBreadcrumb!.Value.Category, fake.LastBreadcrumb!.Value.Message));
        }
    }

    [Fact]
    public void ANativeFailureNeverReachesTheAppAndNeverLeaksItsText()
    {
        using var log = FacadeDiagnostics.Capture();
        using (P3Runtime.With(new FakeData { Throws = true }))
        {
            Assert.False(Bugsee.AddBreadcrumb(new BugseeBreadcrumb("m")));
            Assert.False(Bugsee.GetInstance().AddBreadcrumb(new BugseeBreadcrumb("m")));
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
            Assert.False(Bugsee.AddBreadcrumb(new BugseeBreadcrumb("m")));
        }
        Assert.Contains("no native Bugsee SDK", Assert.Single(log.Messages));
    }
}
