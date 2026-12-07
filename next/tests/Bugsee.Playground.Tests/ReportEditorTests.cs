using Bugsee.Playground.Core;
using BugseePlugin;
using Xunit;

namespace Bugsee.Playground.Tests;

public class ReportEditorTests
{
    private sealed class FakeReport : IBugseeExtendedReport
    {
        public string? Summary { get; set; }
        public string? Description { get; set; }
        public byte[]? ScreenshotData { get; set; }
        public IDictionary<string, object>? Attributes { get; set; }
        public IList<string>? Labels { get; set; }
        public BugseeSeverityLevel Severity { get; set; }
        public IList<IBugseeAttachment>? Attachments { get; set; }
    }

    private static (FakeReport R, List<string> Log) Run(ReportEditKind k, FakeReport? r = null)
    {
        r ??= new FakeReport();
        var log = new List<string>();
        ReportEditor.Apply(r, k, log.Add);
        return (r, log);
    }

    [Fact]
    public void Limit_model_accepts_five_files_and_refuses_the_sixth()
    {
        Assert.Equal(new[] { true, true, true, true, true, false }, AttachmentLimitModel.Evaluate(new[] { 1, 1, 1, 1, 1, 1 }));
    }

    [Fact]
    public void Limit_model_accepts_exactly_three_mebibytes_and_refuses_one_byte_more()
    {
        Assert.Equal(new[] { true, false, true }, AttachmentLimitModel.Evaluate(new[] { AttachmentLimits.MaxBytes, AttachmentLimits.MaxBytes + 1, 0 }));
    }

    [Fact]
    public void A_refused_file_does_not_use_a_slot()
    {
        var sizes = new[] { AttachmentLimits.MaxBytes + 1, 1, 1, 1, 1, 1, 1 };
        Assert.Equal(new[] { false, true, true, true, true, true, false }, AttachmentLimitModel.Evaluate(sizes));
    }

    [Fact]
    public void Nothing_is_edited_for_None()
    {
        var (r, log) = Run(ReportEditKind.None);
        Assert.Null(r.Summary);
        Assert.Null(r.Attachments);
        Assert.Empty(log);
    }

    [Fact]
    public void Fields_are_set_and_each_edit_is_logged()
    {
        var (r, log) = Run(ReportEditKind.Summary | ReportEditKind.Description | ReportEditKind.Severity | ReportEditKind.Labels | ReportEditKind.Attribute);
        Assert.Equal("Playground: edited in CreateReport", r.Summary);
        Assert.False(string.IsNullOrEmpty(r.Description));
        Assert.Equal(BugseeSeverityLevel.High, r.Severity);
        Assert.Equal(new[] { "playground", "create-report" }, r.Labels);
        Assert.Equal("playground", r.Attributes!["pg_report_attr"]);
        Assert.Equal(5, log.Count);
    }

    [Fact]
    public void Labels_are_added_to_existing_ones_without_duplicates()
    {
        var (r, _) = Run(ReportEditKind.Labels, new FakeReport { Labels = new List<string> { "keep", "playground" } });
        Assert.Equal(new[] { "keep", "playground", "create-report" }, r.Labels);
    }

    [Fact]
    public void Existing_attributes_survive()
    {
        var (r, _) = Run(ReportEditKind.Attribute, new FakeReport { Attributes = new Dictionary<string, object> { ["a"] = 1 } });
        Assert.Equal(1, r.Attributes!["a"]);
        Assert.Contains("pg_report_attr", r.Attributes.Keys);
    }

    [Fact]
    public void Text_and_image_attachments_carry_bytes_and_names()
    {
        var (r, log) = Run(ReportEditKind.AttachText | ReportEditKind.AttachImage);
        Assert.Equal(new[] { "playground-note.txt", "playground-pixel.png" }, r.Attachments!.Select(a => a.Name));
        Assert.All(r.Attachments!, a => Assert.NotEmpty(((BugseeAttachment)a).DataBytes!));
        Assert.Contains(log, l => l.Contains("expected kept"));
    }

    [Fact]
    public void Too_large_is_added_but_the_log_says_it_is_expected_to_be_refused_at_Upload()
    {
        var (r, log) = Run(ReportEditKind.AttachText | ReportEditKind.AttachTooLarge);
        Assert.Equal(2, r.Attachments!.Count);
        Assert.Contains(log, l => l.Contains("playground-too-large.bin") && l.Contains("refused"));
        Assert.Contains(log, l => l.Contains("playground-note.txt") && l.Contains("kept"));
    }

    [Fact]
    public void Beyond_count_adds_six_files_and_expects_the_sixth_refused()
    {
        var (r, log) = Run(ReportEditKind.AttachBeyondCount);
        Assert.Equal(6, r.Attachments!.Count);
        Assert.Contains(log, l => l.Contains("playground-file-6.txt") && l.Contains("refused"));
    }

    [Fact]
    public void Existing_attachments_are_kept_and_count_towards_the_limit()
    {
        var existing = new List<IBugseeAttachment> { new BugseeAttachment { Name = "old.txt", DataString = "x" } };
        var (r, log) = Run(ReportEditKind.AttachBeyondCount, new FakeReport { Attachments = existing });
        Assert.Equal(7, r.Attachments!.Count);
        Assert.Equal("old.txt", r.Attachments![0].Name);
        Assert.Contains(log, l => l.Contains("playground-file-5.txt") && l.Contains("refused"));
    }
}
