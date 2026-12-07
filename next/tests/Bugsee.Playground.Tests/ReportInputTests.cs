using Bugsee.Playground.Core;
using BugseePlugin;
using Xunit;

namespace Bugsee.Playground.Tests;

public class ReportInputTests
{
    [Fact]
    public void Labels_are_split_trimmed_deduplicated_and_ordered()
    {
        Assert.Equal(new[] { "a", "b", "c" }, ReportInput.ParseLabels(" a, b;;a\n c ,"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  , ; ")]
    public void Blank_label_text_gives_no_labels(string? text) => Assert.Empty(ReportInput.ParseLabels(text));

    [Fact]
    public void Label_duplicates_are_case_sensitive() => Assert.Equal(new[] { "a", "A" }, ReportInput.ParseLabels("a,A"));

    [Fact]
    public void Severity_choices_start_with_none_then_every_level()
    {
        Assert.Equal(new[] { "(none)", "Low", "Medium", "High", "Critical", "Blocker" }, ReportInput.SeverityChoices);
    }

    [Theory]
    [InlineData("High", BugseeSeverityLevel.High)]
    [InlineData("blocker", BugseeSeverityLevel.Blocker)]
    [InlineData(" Low ", BugseeSeverityLevel.Low)]
    public void Severity_parses_names(string text, BugseeSeverityLevel expected) => Assert.Equal(expected, ReportInput.ParseSeverity(text));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("(none)")]
    [InlineData("Huge")]
    [InlineData("3")]
    public void Severity_without_a_known_name_is_null(string? text) => Assert.Null(ReportInput.ParseSeverity(text));

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("  ", null)]
    [InlineData(" x ", " x ")]
    public void Blank_text_becomes_null_otherwise_unchanged(string? text, string? expected) => Assert.Equal(expected, ReportInput.NullIfBlank(text));
}

public class AttachmentSamplesTests
{
    [Fact]
    public void The_limits_are_five_files_of_three_mebibytes()
    {
        Assert.Equal(5, AttachmentLimits.MaxPerReport);
        Assert.Equal(3 * 1024 * 1024, AttachmentLimits.MaxBytes);
    }

    [Fact]
    public void Text_is_utf8_plain_text()
    {
        var t = AttachmentSamples.Text();
        Assert.EndsWith(".txt", t.Name);
        Assert.Equal("text/plain", t.MimeType);
        Assert.NotEmpty(t.Bytes);
        Assert.Contains("Bugsee Playground", System.Text.Encoding.UTF8.GetString(t.Bytes));
    }

    [Fact]
    public void Image_is_a_png()
    {
        var i = AttachmentSamples.Image();
        Assert.EndsWith(".png", i.Name);
        Assert.Equal("image/png", i.MimeType);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, i.Bytes.Take(8).ToArray());
        Assert.Equal(new byte[] { 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82 }, i.Bytes.TakeLast(8).ToArray());
    }

    [Fact]
    public void At_limit_is_exactly_the_limit_and_too_large_is_one_byte_over()
    {
        Assert.Equal(AttachmentLimits.MaxBytes, AttachmentSamples.AtLimit().Bytes.Length);
        Assert.Equal(AttachmentLimits.MaxBytes + 1, AttachmentSamples.TooLarge().Bytes.Length);
    }

    [Fact]
    public void Many_gives_distinct_names()
    {
        var many = AttachmentSamples.Many(7);
        Assert.Equal(7, many.Count);
        Assert.Equal(7, many.Select(m => m.Name).Distinct().Count());
        Assert.Empty(AttachmentSamples.Many(0));
    }
}
