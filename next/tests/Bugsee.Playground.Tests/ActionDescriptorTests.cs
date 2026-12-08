using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

public class ActionDescriptorTests
{
    private static ActionDescriptor Make(string id = "data.attr.set", string label = "Set attribute", string call = "Bugsee.SetAttribute(\"plan\", \"pro\")",
        string expect = "The report shows plan = pro under Attributes.", bool destructive = false, string? issue = null) =>
        new(id, label, call, expect, destructive, issue);

    [Fact]
    public void A_descriptor_keeps_its_parts_and_defaults_to_non_destructive_without_an_issue()
    {
        var a = Make();
        Assert.Equal("data.attr.set", a.Id);
        Assert.Equal("Set attribute", a.Label);
        Assert.Equal("Bugsee.SetAttribute(\"plan\", \"pro\")", a.CallText);
        Assert.False(a.Destructive);
        Assert.False(a.NeedsConfirm);
        Assert.Null(a.KnownIssue);
    }

    [Fact]
    public void The_expect_line_is_prefixed_for_display() =>
        Assert.Equal("Expect: The report shows plan = pro under Attributes.", Make().ExpectLine);

    [Fact]
    public void A_destructive_action_needs_confirmation() => Assert.True(Make(destructive: true).NeedsConfirm);

    [Fact]
    public void A_known_issue_id_resolves_through_the_registry()
    {
        var a = Make(issue: "cocoa-196");
        Assert.Same(KnownIssues.Get("cocoa-196"), a.KnownIssue);
    }

    [Fact]
    public void An_unknown_known_issue_id_is_rejected_at_construction() =>
        Assert.Throws<ArgumentException>(() => Make(issue: "nope-0"));

    [Theory]
    [InlineData("", "l", "c", "e")]
    [InlineData("a b", "l", "c", "e")]
    [InlineData("id", " ", "c", "e")]
    [InlineData("id", "l", "", "e")]
    [InlineData("id", "l", "c", "  ")]
    [InlineData("id", "l", "c", "Expect: already prefixed")]
    public void Blank_parts_and_a_doubled_prefix_are_rejected(string id, string label, string call, string expect) =>
        Assert.Throws<ArgumentException>(() => Make(id, label, call, expect));

    [Fact]
    public void Text_is_trimmed()
    {
        var a = Make(label: "  Set  ", expect: "  something  ");
        Assert.Equal("Set", a.Label);
        Assert.Equal("Expect: something", a.ExpectLine);
    }
}
