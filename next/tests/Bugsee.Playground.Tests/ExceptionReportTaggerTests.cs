using Bugsee.Playground.Core;
using BugseePlugin;
using Xunit;

namespace Bugsee.Playground.Tests;

public class ExceptionReportTaggerTests
{
    private sealed class Proxy : IBugseeReportProxy
    {
        public string Id { get; init; } = "r1";
        public BugseeIssueType Type { get; init; } = BugseeIssueType.Error;
        public BugseeSeverityLevel? Severity { get; set; }
        public string? Summary { get; set; }
        public string? Description { get; set; }
        public string? UserIdentifier { get; set; }
        public IReadOnlyList<string> Labels { get; set; } = new List<string>();
        public IReadOnlyDictionary<string, object> Attributes { get; } = new Dictionary<string, object>();
        public bool AddAttachment(string path, string name, string? mimeType = null, bool move = false) => false;
        public bool AddAttachment(byte[] data, string name) => false;
        public bool AddAttachment(byte[] data, string name, string? mimeType) => false;
        public void ClearAttachments() { }
    }

    private sealed class Inner : IBugseeReportHandler
    {
        public readonly List<string> Calls = new();
        public ValueTask OnBeforeReportCreatedAsync(IBugseeReportProxy report, CancellationToken ct) { Calls.Add("before:" + report.Id); return default; }
        public ValueTask OnAfterReportCreatedAsync(IBugseeReportProxy report, CancellationToken ct) { Calls.Add("after:" + string.Join("+", report.Labels)); return default; }
    }

    private static readonly ExceptionReportTag Tag = new("Pg.Handled", new[] { "pg-errors", "handled" }, BugseeSeverityLevel.High);
    private static readonly ExceptionReportTag Other = new("shop.payment", new[] { "shop" }, BugseeSeverityLevel.Medium);

    [Fact]
    public async Task An_announced_error_report_gets_the_labels_and_the_severity()
    {
        var t = new ExceptionReportTagger();
        var p = new Proxy();
        using (t.Expect(Tag))
        {
            await t.OnAfterReportCreatedAsync(p, CancellationToken.None);
        }
        Assert.Equal(new[] { "pg-errors", "handled" }, p.Labels);
        Assert.Equal(BugseeSeverityLevel.High, p.Severity);
    }

    [Fact]
    public async Task Labels_already_on_the_report_are_kept_and_not_duplicated()
    {
        var t = new ExceptionReportTagger();
        var p = new Proxy { Labels = new[] { "handled", "x" } };
        using (t.Expect(Tag))
        {
            await t.OnAfterReportCreatedAsync(p, CancellationToken.None);
        }
        Assert.Equal(new[] { "handled", "x", "pg-errors" }, p.Labels);
    }

    [Theory]
    [InlineData(BugseeIssueType.Bug)]
    [InlineData(BugseeIssueType.Crash)]
    public async Task Only_error_reports_are_tagged(BugseeIssueType type)
    {
        var t = new ExceptionReportTagger();
        var p = new Proxy { Type = type };
        using (t.Expect(Tag))
        {
            await t.OnAfterReportCreatedAsync(p, CancellationToken.None);
        }
        Assert.Empty(p.Labels);
        Assert.Null(p.Severity);
    }

    [Fact]
    public async Task Without_an_announcement_nothing_changes()
    {
        var t = new ExceptionReportTagger();
        var p = new Proxy();
        await t.OnAfterReportCreatedAsync(p, CancellationToken.None);
        Assert.Empty(p.Labels);
        Assert.Null(p.Severity);
    }

    [Fact]
    public async Task A_disposed_announcement_is_gone()
    {
        var t = new ExceptionReportTagger();
        t.Expect(Tag).Dispose();
        var p = new Proxy();
        await t.OnAfterReportCreatedAsync(p, CancellationToken.None);
        Assert.Empty(p.Labels);
    }

    [Fact]
    public async Task After_is_at_least_once_the_same_report_gets_the_same_tag_again()
    {
        var t = new ExceptionReportTagger();
        using var _ = t.Expect(Tag);
        using var __ = t.Expect(Other);
        var p = new Proxy { Id = "a" };
        await t.OnAfterReportCreatedAsync(p, CancellationToken.None);
        p.Labels = Array.Empty<string>();
        p.Severity = null;
        await t.OnAfterReportCreatedAsync(p, CancellationToken.None);
        Assert.Equal(new[] { "pg-errors", "handled" }, p.Labels);
        var q = new Proxy { Id = "b" };
        await t.OnAfterReportCreatedAsync(q, CancellationToken.None);
        Assert.Equal(new[] { "shop" }, q.Labels);
        Assert.Equal(BugseeSeverityLevel.Medium, q.Severity);
    }

    [Fact]
    public async Task Announcements_are_matched_in_the_order_they_were_made()
    {
        var t = new ExceptionReportTagger();
        using var a = t.Expect(Tag);
        using var b = t.Expect(Other);
        var first = new Proxy { Id = "1" };
        var second = new Proxy { Id = "2" };
        await t.OnAfterReportCreatedAsync(first, CancellationToken.None);
        await t.OnAfterReportCreatedAsync(second, CancellationToken.None);
        Assert.Equal(BugseeSeverityLevel.High, first.Severity);
        Assert.Equal(BugseeSeverityLevel.Medium, second.Severity);
    }

    [Fact]
    public async Task LogAsync_announces_for_the_duration_of_the_call_and_returns_its_result()
    {
        var t = new ExceptionReportTagger();
        var p = new Proxy();
        var result = await t.LogAsync(Tag, async () =>
        {
            await t.OnAfterReportCreatedAsync(p, CancellationToken.None);
            return true;
        });
        Assert.True(result);
        Assert.Equal(BugseeSeverityLevel.High, p.Severity);
        var late = new Proxy { Id = "late" };
        await t.OnAfterReportCreatedAsync(late, CancellationToken.None);
        Assert.Empty(late.Labels);
    }

    [Fact]
    public async Task LogAsync_ends_the_announcement_when_the_call_throws()
    {
        var t = new ExceptionReportTagger();
        await Assert.ThrowsAsync<InvalidOperationException>(() => t.LogAsync(Tag, () => throw new InvalidOperationException()));
        var p = new Proxy();
        await t.OnAfterReportCreatedAsync(p, CancellationToken.None);
        Assert.Empty(p.Labels);
    }

    [Fact]
    public async Task The_inner_handler_runs_after_the_tags_and_sees_them()
    {
        var inner = new Inner();
        var t = new ExceptionReportTagger(() => inner);
        var p = new Proxy();
        await t.OnBeforeReportCreatedAsync(p, CancellationToken.None);
        using (t.Expect(Tag))
        {
            await t.OnAfterReportCreatedAsync(p, CancellationToken.None);
        }
        Assert.Equal(new[] { "before:r1", "after:pg-errors+handled" }, inner.Calls);
    }

    [Fact]
    public async Task An_inner_handler_that_is_off_is_skipped()
    {
        var t = new ExceptionReportTagger(() => null);
        var p = new Proxy();
        await t.OnBeforeReportCreatedAsync(p, CancellationToken.None);
        await t.OnAfterReportCreatedAsync(p, CancellationToken.None);
    }
}
