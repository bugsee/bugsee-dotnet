using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

public class KnownIssuesTests
{
    [Fact]
    public void Ids_are_unique_and_every_entry_is_complete()
    {
        Assert.NotEmpty(KnownIssues.All);
        Assert.Equal(KnownIssues.All.Count, KnownIssues.All.Select(i => i.Id).Distinct().Count());
        foreach (var i in KnownIssues.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(i.Id));
            Assert.False(string.IsNullOrWhiteSpace(i.Title));
        }
    }

    [Fact]
    public void Links_point_at_the_public_Bugsee_SDK_repositories_only()
    {
        foreach (var i in KnownIssues.All)
        {
            Assert.Matches(@"^https://github\.com/bugsee/bugsee-(cocoa|android)/issues/\d+$", i.Url);
        }
    }

    [Fact]
    public void Each_issue_is_scoped_to_the_platform_its_repository_belongs_to()
    {
        foreach (var i in KnownIssues.All)
        {
            Assert.Equal(i.Url.Contains("bugsee-cocoa") ? KnownIssuePlatform.Ios : KnownIssuePlatform.Android, i.Platform);
        }
    }

    [Fact]
    public void Get_finds_by_id_and_throws_for_an_unknown_one()
    {
        Assert.Equal("cocoa-196", KnownIssues.Get("cocoa-196").Id);
        Assert.Throws<KeyNotFoundException>(() => KnownIssues.Get("nope-0"));
        Assert.True(KnownIssues.TryGet("android-250", out var a));
        Assert.Equal(KnownIssuePlatform.Android, a!.Platform);
        Assert.False(KnownIssues.TryGet("nope-0", out _));
    }

    [Fact]
    public void ForPlatform_returns_that_platforms_issues_and_the_cross_platform_ones()
    {
        var ios = KnownIssues.ForPlatform(PlaygroundPlatform.Ios);
        Assert.All(ios, i => Assert.NotEqual(KnownIssuePlatform.Android, i.Platform));
        Assert.Contains(ios, i => i.Id == "cocoa-196");
        Assert.DoesNotContain(ios, i => i.Id == "android-250");
    }
}
