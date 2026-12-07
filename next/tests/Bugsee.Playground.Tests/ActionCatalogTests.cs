using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

public class ActionCatalogTests
{
    // Actions that belong to the Bugsee.Feedback package or are demos; they have no row in ApiCoverage (which maps the Bugsee assembly).
    private static readonly string[] ExtraBases = { "reports.feedback.register", "reports.feedback.message-sent", "data.stop-demo" };

    // Coverage ids the Playground does not exercise yet (reported as unfinished).
    private static readonly string[] KnownGaps = { "reports.view-hierarchy.provider" };

    private static IEnumerable<ApiCoverageEntry> Rows(PlaygroundScreen screen) => ApiCoverage.Entries.Where(e => e.Screen == screen);

    private static bool BelongsTo(string id, string baseId) => id == baseId || id.StartsWith(baseId + ".", StringComparison.Ordinal);

    public static IEnumerable<object[]> Catalogs()
    {
        yield return new object[] { PlaygroundScreen.Reports, ReportsActions.All };
        yield return new object[] { PlaygroundScreen.Data, DataActions.All };
    }

    [Theory]
    [MemberData(nameof(Catalogs))]
    public void Ids_are_unique_and_every_id_extends_a_coverage_id_of_the_screen(PlaygroundScreen screen, IReadOnlyList<ActionDescriptor> all)
    {
        Assert.NotEmpty(all);
        Assert.Equal(all.Count, all.Select(a => a.Id).Distinct().Count());
        var bases = Rows(screen).Select(e => e.ActionId).Distinct().Concat(ExtraBases).ToArray();
        foreach (var a in all)
        {
            Assert.True(bases.Any(b => BelongsTo(a.Id, b)), $"{a.Id} does not extend a coverage id of {screen}");
        }
    }

    [Theory]
    [MemberData(nameof(Catalogs))]
    public void Every_coverage_id_of_the_screen_has_an_action_except_the_known_gaps(PlaygroundScreen screen, IReadOnlyList<ActionDescriptor> all)
    {
        foreach (var id in Rows(screen).Select(e => e.ActionId).Distinct().Except(KnownGaps))
        {
            Assert.True(all.Any(a => BelongsTo(a.Id, id)), $"no action implements {id}");
        }
    }

    [Theory]
    [MemberData(nameof(Catalogs))]
    public void The_call_text_names_an_api_of_its_coverage_row(PlaygroundScreen screen, IReadOnlyList<ActionDescriptor> all)
    {
        foreach (var a in all.Where(x => !ExtraBases.Any(b => BelongsTo(x.Id, b))))
        {
            var baseId = Rows(screen).Select(e => e.ActionId).Distinct().Where(b => BelongsTo(a.Id, b)).OrderByDescending(b => b.Length).First();
            var tokens = Rows(screen).Where(e => e.ActionId == baseId).SelectMany(e =>
            {
                var api = e.Api.TrimStart('I');
                var parts = e.Api.Split('.');
                return parts.Length == 1 || parts[1] == "*" ? new[] { parts[0].TrimStart('I'), parts[0] } : new[] { parts[1], parts[0] + "." + parts[1] };
            }).Distinct().ToArray();
            Assert.True(tokens.Any(t => a.CallText.Contains(t)), $"{a.Id}: call text '{a.CallText}' mentions none of {string.Join(", ", tokens)}");
        }
    }

    [Fact]
    public void Feedback_and_attachment_limit_actions_are_present()
    {
        var ids = ReportsActions.All.Select(a => a.Id).ToArray();
        foreach (var id in new[] { "reports.feedback.show", "reports.feedback.greeting", "reports.feedback.register", "reports.feedback.message-sent", "reports.feedback.messages-handler", "reports.show", "reports.upload", "reports.create", "reports.handler", "reports.view-hierarchy.capture", "reports.notify" })
        {
            Assert.Contains(id, ids);
        }
        Assert.Contains(ReportsActions.All, a => a.CallText.Contains("PresetReportHandler"));
    }

    [Fact]
    public void Data_has_every_attribute_sample_and_the_stop_demo_is_destructive()
    {
        foreach (var s in AttributeSamples.All)
        {
            Assert.Contains(DataActions.All, a => a.Id == "data.attr.set." + s.Key && a.CallText == s.CallText);
        }
        Assert.Contains(DataActions.All, a => a.Id == "data.stop-demo" && a.Destructive);
    }

    [Fact]
    public void Accepted_and_refused_attribute_samples_say_so_in_their_expect_line()
    {
        foreach (var s in AttributeSamples.All)
        {
            var a = DataActions.All.Single(x => x.Id == "data.attr.set." + s.Key);
            Assert.Contains(s.Accepted ? "True" : "False", a.Expect);
        }
    }

    [Fact]
    public void Platform_restricted_actions_say_so()
    {
        Assert.Contains(ReportsActions.All, a => a.Expect.Contains("Android only") || a.Expect.Contains("iOS only"));
    }
}
