using Bugsee.Playground.Core;
using BugseePlugin;
using Xunit;

namespace Bugsee.Playground.Tests;

public class PresetReportHandlerTests
{
    private sealed class FakeProxy : IBugseeReportProxy
    {
        public string Id { get; init; } = "r1";
        public BugseeIssueType Type { get; init; } = BugseeIssueType.Bug;
        public BugseeSeverityLevel? Severity { get; set; }
        public string? Summary { get; set; }
        public string? Description { get; set; }
        public string? UserIdentifier { get; set; }
        public IReadOnlyList<string> Labels { get; set; } = new List<string>();
        public IReadOnlyDictionary<string, object> Attributes { get; } = new Dictionary<string, object>();
        public List<(string Name, int Length, string? Mime)> Added { get; } = new();
        public int Cleared { get; private set; }
        public int Accept { get; set; } = AttachmentLimits.MaxPerReport;

        public bool AddAttachment(string path, string name, string? mimeType = null, bool move = false) => false;
        public bool AddAttachment(byte[] data, string name) => AddAttachment(data, name, null);

        public bool AddAttachment(byte[] data, string name, string? mimeType)
        {
            var ok = Added.Count < Accept && data.Length <= AttachmentLimits.MaxBytes;
            if (ok)
            {
                Added.Add((name, data.Length, mimeType));
            }
            return ok;
        }

        public void ClearAttachments()
        {
            Cleared++;
            Added.Clear();
        }
    }

    private static async Task<(FakeProxy Proxy, List<string> Log)> Run(ReportHandlerPreset p, FakeProxy? proxy = null)
    {
        proxy ??= new FakeProxy();
        var log = new List<string>();
        var h = new PresetReportHandler(p, log.Add);
        await h.OnBeforeReportCreatedAsync(proxy, CancellationToken.None);
        await h.OnAfterReportCreatedAsync(proxy, CancellationToken.None);
        return (proxy, log);
    }

    [Fact]
    public async Task No_preset_changes_nothing()
    {
        var (p, _) = await Run(ReportHandlerPreset.None);
        Assert.Empty(p.Labels);
        Assert.Empty(p.Added);
        Assert.Equal(0, p.Cleared);
    }

    [Fact]
    public async Task AddLabels_keeps_existing_labels_and_appends_ours_once()
    {
        var proxy = new FakeProxy { Labels = new List<string> { "mine", "playground" } };
        var (p, _) = await Run(ReportHandlerPreset.AddLabels, proxy);
        Assert.Equal(new[] { "mine", "playground", "handler" }, p.Labels);
    }

    [Fact]
    public async Task AttachText_and_image_add_files_with_their_mime_types()
    {
        var (p, log) = await Run(ReportHandlerPreset.AttachText | ReportHandlerPreset.AttachImage);
        Assert.Equal(new[] { "playground-note.txt", "playground-pixel.png" }, p.Added.Select(a => a.Name));
        Assert.Equal(new[] { "text/plain", "image/png" }, p.Added.Select(a => a.Mime));
        Assert.Contains(log, l => l.Contains("playground-note.txt") && l.Contains("accepted"));
    }

    [Fact]
    public async Task A_refused_attachment_is_logged_as_refused_with_its_size()
    {
        var (p, log) = await Run(ReportHandlerPreset.AttachTooLarge);
        Assert.Empty(p.Added);
        var line = Assert.Single(log, l => l.Contains("playground-too-large.bin"));
        Assert.Contains("refused", line);
        Assert.Contains((AttachmentLimits.MaxBytes + 1).ToString(), line);
    }

    [Fact]
    public async Task Beyond_the_count_limit_the_sixth_file_is_refused_and_the_log_says_which()
    {
        var (p, log) = await Run(ReportHandlerPreset.AttachBeyondCount);
        Assert.Equal(AttachmentLimits.MaxPerReport, p.Added.Count);
        Assert.Equal(AttachmentLimits.MaxPerReport + 1, log.Count(l => l.Contains("playground-file-")));
        Assert.Contains(log, l => l.Contains("playground-file-6.txt") && l.Contains("refused"));
        Assert.Contains(log, l => l.Contains("playground-file-5.txt") && l.Contains("accepted"));
    }

    [Fact]
    public async Task Strip_clears_attachments_and_labels_and_cannot_cancel_the_report()
    {
        var proxy = new FakeProxy { Labels = new List<string> { "x" } };
        proxy.AddAttachment(new byte[1], "old.bin");
        var (p, log) = await Run(ReportHandlerPreset.Strip, proxy);
        Assert.Empty(p.Labels);
        Assert.Empty(p.Added);
        Assert.Equal(1, p.Cleared);
        Assert.Contains(log, l => l.Contains("cannot cancel"));
    }

    [Fact]
    public async Task The_after_edits_run_once_per_report_id_even_if_the_sdk_calls_twice()
    {
        var proxy = new FakeProxy();
        var h = new PresetReportHandler(ReportHandlerPreset.AttachText | ReportHandlerPreset.AddLabels);
        await h.OnAfterReportCreatedAsync(proxy, CancellationToken.None);
        await h.OnAfterReportCreatedAsync(proxy, CancellationToken.None);
        Assert.Single(proxy.Added);
        Assert.Equal(2, proxy.Labels.Count);
    }

    [Fact]
    public async Task Another_report_id_is_handled_again()
    {
        var h = new PresetReportHandler(ReportHandlerPreset.AttachText);
        var a = new FakeProxy { Id = "a" };
        var b = new FakeProxy { Id = "b" };
        await h.OnAfterReportCreatedAsync(a, CancellationToken.None);
        await h.OnAfterReportCreatedAsync(b, CancellationToken.None);
        Assert.Single(a.Added);
        Assert.Single(b.Added);
    }

    [Fact]
    public async Task The_before_hook_only_logs_and_makes_no_edits()
    {
        var proxy = new FakeProxy { Type = BugseeIssueType.Crash };
        var log = new List<string>();
        var h = new PresetReportHandler(ReportHandlerPreset.AddLabels | ReportHandlerPreset.AttachText | ReportHandlerPreset.Strip, log.Add);
        await h.OnBeforeReportCreatedAsync(proxy, CancellationToken.None);
        Assert.Empty(proxy.Labels);
        Assert.Empty(proxy.Added);
        Assert.Contains(log, l => l.Contains("before") && l.Contains("Crash") && l.Contains("r1"));
    }

    [Fact]
    public async Task A_cancelled_token_stops_before_editing()
    {
        var proxy = new FakeProxy();
        var h = new PresetReportHandler(ReportHandlerPreset.AttachText);
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await h.OnAfterReportCreatedAsync(proxy, cts.Token);
        Assert.Empty(proxy.Added);
    }
}
