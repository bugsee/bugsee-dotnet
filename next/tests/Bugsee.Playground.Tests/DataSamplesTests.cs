using Bugsee.Playground.Core;
using BugseePlugin;
using Xunit;

namespace Bugsee.Playground.Tests;

using Bugsee = BugseePlugin.Bugsee;

[Collection("static facade")]
public class AttributeProbesTests : IDisposable
{
    public AttributeProbesTests()
    {
        Bugsee.ClearAllAttributes();
        Bugsee.SetAttribute("pg_int", 42);
        Bugsee.SetAttribute("pg_long", 9_000_000_000L);
        Bugsee.SetAttribute("pg_double", 3.14);
    }

    public void Dispose() => Bugsee.ClearAllAttributes();

    public static IEnumerable<object[]> Probes => AttributeProbes.All.Select(p => new object[] { p });

    [Theory]
    [MemberData(nameof(Probes))]
    public void Running_a_probe_gives_the_documented_result(AttributeProbe probe) => Assert.Equal(probe.Result, probe.Run());

    [Fact]
    public void Probes_have_unique_keys_and_each_call_text_is_a_GetAttribute_call()
    {
        Assert.True(AttributeProbes.All.Count >= 6);
        Assert.Equal(AttributeProbes.All.Count, AttributeProbes.All.Select(p => p.Key).Distinct().Count());
        Assert.All(AttributeProbes.All, p =>
        {
            Assert.Contains("Bugsee.GetAttribute", p.CallText);
            Assert.False(string.IsNullOrWhiteSpace(p.Why));
        });
        Assert.Contains(AttributeProbes.All, p => p.Result.StartsWith("False"));
        Assert.Contains(AttributeProbes.All, p => p.Result.StartsWith("True"));
    }
}

public class BreadcrumbSamplesTests
{
    [Fact]
    public void There_is_one_sample_per_level_and_a_plain_one()
    {
        var levels = BreadcrumbSamples.All.Select(s => s.Create().Level).ToArray();
        foreach (var l in Enum.GetValues<BreadcrumbLevel>())
        {
            Assert.Contains(l, levels);
        }
        Assert.Contains(BreadcrumbSamples.All, s => s.Create().Category == null && s.Create().Data == null);
    }

    [Fact]
    public void The_built_crumb_matches_its_call_text()
    {
        foreach (var s in BreadcrumbSamples.All)
        {
            var c = s.Create();
            Assert.Contains($"\"{c.Text}\"", s.CallText);
            if (c.Category != null)
            {
                Assert.Contains($"\"{c.Category}\"", s.CallText);
                Assert.Contains("BreadcrumbLevel." + c.Level, s.CallText);
            }
            Assert.StartsWith("Bugsee.AddBreadcrumb(new BugseeBreadcrumb(", s.CallText);
        }
    }

    [Fact]
    public void Keys_are_unique_and_each_call_builds_a_new_crumb()
    {
        Assert.Equal(BreadcrumbSamples.All.Count, BreadcrumbSamples.All.Select(s => s.Key).Distinct().Count());
        var s = BreadcrumbSamples.All[0];
        Assert.NotSame(s.Create(), s.Create());
    }
}

public class StopDemoTests
{
    [Fact]
    public void Calls_after_a_stop_are_described_as_discarded_whatever_the_bool_says()
    {
        var lines = StopDemo.Describe(new StopObservation(BugseeStatus.Stopped, true, false, true));
        var text = string.Join("\n", lines);
        Assert.Contains("Stopped", text);
        Assert.Contains("Event", text);
        Assert.Contains("discarded", text);
        Assert.Contains("SetAttribute", text);
        Assert.Contains("not discarded", text);
        Assert.Contains("launch again", text);
        Assert.Contains("True", lines.First(l => l.Contains("Event")));
        Assert.Contains("False", lines.First(l => l.Contains("SetAttribute")));
    }

    [Fact]
    public void A_status_other_than_stopped_gets_a_warning_that_the_demo_did_not_stop_anything()
    {
        var lines = StopDemo.Describe(new StopObservation(BugseeStatus.NotLaunched, false, false, false));
        Assert.Contains(lines, l => l.Contains("NotLaunched") && l.Contains("not Stopped"));
    }
}

public class FeedbackEventFormatterTests
{
    [Fact]
    public void New_messages_are_counted_and_quoted()
    {
        Assert.Equal("new feedback messages (2): \"a\" | \"b\"", FeedbackEventFormatter.NewMessages(new[] { "a", "b" }));
    }

    [Fact]
    public void No_messages_is_zero()
    {
        Assert.Equal("new feedback messages (0)", FeedbackEventFormatter.NewMessages(null));
        Assert.Equal("new feedback messages (0)", FeedbackEventFormatter.NewMessages(Array.Empty<string>()));
    }

    [Fact]
    public void Long_messages_are_cut()
    {
        var line = FeedbackEventFormatter.NewMessages(new[] { new string('x', 200) });
        Assert.Contains("...", line);
        Assert.True(line.Length < 140);
    }

    [Fact]
    public void Message_sent_quotes_the_text_and_handles_null()
    {
        Assert.Equal("feedback message sent: \"hi\"", FeedbackEventFormatter.MessageSent("hi"));
        Assert.Equal("feedback message sent: null", FeedbackEventFormatter.MessageSent(null));
    }
}
