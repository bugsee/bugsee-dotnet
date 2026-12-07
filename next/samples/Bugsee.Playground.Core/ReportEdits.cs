using BugseePlugin;

namespace Bugsee.Playground.Core;

/// <summary>What <see cref="ReportEditor"/> changes on an extended report created with <c>CreateReport</c>. Combine with <c>|</c>.</summary>
[Flags]
public enum ReportEditKind
{
    None = 0,
    Summary = 1,
    Description = 2,
    Severity = 4,
    Labels = 8,
    Attribute = 16,
    AttachText = 32,
    AttachImage = 64,
    AttachTooLarge = 128,
    AttachBeyondCount = 256,
}

/// <summary>The documented attachment rules (5 per report, 3 MiB each, in the order given) as a pure function, to say what a report should keep.</summary>
public static class AttachmentLimitModel
{
    /// <summary>One flag per size in order: true when the file is within 3 MiB and fewer than 5 files were kept before it.</summary>
    public static IReadOnlyList<bool> Evaluate(IEnumerable<int> sizes)
    {
        var kept = 0;
        var result = new List<bool>();
        foreach (var size in sizes)
        {
            var ok = size <= AttachmentLimits.MaxBytes && kept < AttachmentLimits.MaxPerReport;
            if (ok)
            {
                kept++;
            }
            result.Add(ok);
        }
        return result;
    }
}

/// <summary>Edits an <see cref="IBugseeExtendedReport"/> the way a person would in a <c>CreateReport</c> callback, and says what each edit does.</summary>
public static class ReportEditor
{
    public static void Apply(IBugseeExtendedReport report, ReportEditKind edits, Action<string> log)
    {
        if (edits.HasFlag(ReportEditKind.Summary))
        {
            report.Summary = "Playground: edited in CreateReport";
            log($"Summary = \"{report.Summary}\"");
        }
        if (edits.HasFlag(ReportEditKind.Description))
        {
            report.Description = "Description written by the Playground in the CreateReport callback.";
            log("Description set");
        }
        if (edits.HasFlag(ReportEditKind.Severity))
        {
            report.Severity = BugseeSeverityLevel.High;
            log("Severity = High");
        }
        if (edits.HasFlag(ReportEditKind.Labels))
        {
            report.Labels = (report.Labels ?? new List<string>()).Concat(new[] { "playground", "create-report" }).Distinct(StringComparer.Ordinal).ToList();
            log("Labels = " + string.Join(", ", report.Labels));
        }
        if (edits.HasFlag(ReportEditKind.Attribute))
        {
            report.Attributes = new Dictionary<string, object>(report.Attributes ?? new Dictionary<string, object>()) { ["pg_report_attr"] = "playground" };
            log("Attributes[\"pg_report_attr\"] = \"playground\"");
        }

        var added = new List<SampleAttachment>();
        if (edits.HasFlag(ReportEditKind.AttachText)) { added.Add(AttachmentSamples.Text()); }
        if (edits.HasFlag(ReportEditKind.AttachImage)) { added.Add(AttachmentSamples.Image()); }
        if (edits.HasFlag(ReportEditKind.AttachTooLarge)) { added.Add(AttachmentSamples.TooLarge()); }
        if (edits.HasFlag(ReportEditKind.AttachBeyondCount)) { added.AddRange(AttachmentSamples.Many(AttachmentLimits.MaxPerReport + 1)); }
        if (added.Count == 0)
        {
            return;
        }

        var list = report.Attachments ?? new List<IBugseeAttachment>();
        var before = list.Count;
        foreach (var file in added)
        {
            list.Add(new BugseeAttachment { Name = file.Name, FileName = file.Name, DataBytes = file.Bytes });
        }
        report.Attachments = list;

        // The limits are applied at Upload, in the order given (docs/facade/p5-exceptions-reports.md), so say now what Upload should keep.
        var sizes = Enumerable.Range(0, before).Select(_ => 0).Concat(added.Select(a => a.Bytes.Length)).ToArray();
        var flags = AttachmentLimitModel.Evaluate(sizes);
        log($"attachments added: {added.Count} (report now holds {list.Count}); limits are applied at Upload, expected kept / refused:");
        for (var i = 0; i < added.Count; i++)
        {
            var ok = flags[before + i];
            log($"  {added[i].Name} ({added[i].Bytes.Length} bytes): {(ok ? "expected kept" : "expected refused (over 3 MiB or past the 5th file)")}");
        }
    }
}
