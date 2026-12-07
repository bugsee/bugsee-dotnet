using BugseePlugin;

namespace Bugsee.Playground.Core;

/// <summary>What a Playground report handler does to every report. Combine with <c>|</c>.</summary>
[Flags]
public enum ReportHandlerPreset
{
    None = 0,
    AddLabels = 1,
    AttachText = 2,
    AttachImage = 4,
    AttachTooLarge = 8,
    AttachBeyondCount = 16,
    /// <summary>Clears the report's attachments and labels. A handler cannot cancel a report: the SDK has no such call.</summary>
    Strip = 32,
}

/// <summary>An <see cref="IBugseeReportHandler"/> that applies <see cref="ReportHandlerPreset"/> edits after a report is created and logs every outcome.</summary>
public sealed class PresetReportHandler : IBugseeReportHandler
{
    public static readonly IReadOnlyList<string> Labels = new[] { "playground", "handler" };

    private readonly ReportHandlerPreset _presets;
    private readonly Action<string> _log;
    private readonly HashSet<string> _handled = new();

    public PresetReportHandler(ReportHandlerPreset presets, Action<string>? log = null)
    {
        _presets = presets;
        _log = log ?? (_ => { });
    }

    public ValueTask OnBeforeReportCreatedAsync(IBugseeReportProxy report, CancellationToken cancellationToken)
    {
        _log($"handler before: report {report.Id} ({report.Type})");
        return default;
    }

    // "After" is called at least once per report, so the edits run once per report id.
    public ValueTask OnAfterReportCreatedAsync(IBugseeReportProxy report, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return default;
        }
        bool first;
        lock (_handled)
        {
            first = _handled.Add(report.Id);
        }
        if (!first)
        {
            _log($"handler after: report {report.Id} already handled, skipped");
            return default;
        }
        _log($"handler after: report {report.Id} ({report.Type})");

        if (_presets.HasFlag(ReportHandlerPreset.Strip))
        {
            report.ClearAttachments();
            report.Labels = Array.Empty<string>();
            _log("  strip: attachments and labels cleared (a handler cannot cancel a report: the SDK has no such call)");
        }
        if (_presets.HasFlag(ReportHandlerPreset.AddLabels))
        {
            report.Labels = report.Labels.Concat(Labels).Distinct(StringComparer.Ordinal).ToArray();
            _log("  labels now: " + string.Join(", ", report.Labels));
        }
        if (_presets.HasFlag(ReportHandlerPreset.AttachText))
        {
            Attach(report, AttachmentSamples.Text());
        }
        if (_presets.HasFlag(ReportHandlerPreset.AttachImage))
        {
            Attach(report, AttachmentSamples.Image());
        }
        if (_presets.HasFlag(ReportHandlerPreset.AttachTooLarge))
        {
            Attach(report, AttachmentSamples.TooLarge());
        }
        if (_presets.HasFlag(ReportHandlerPreset.AttachBeyondCount))
        {
            foreach (var file in AttachmentSamples.Many(AttachmentLimits.MaxPerReport + 1))
            {
                Attach(report, file);
            }
        }
        return default;
    }

    private void Attach(IBugseeReportProxy report, SampleAttachment file)
    {
        var ok = report.AddAttachment(file.Bytes, file.Name, file.MimeType);
        _log($"  AddAttachment({file.Name}, {file.Bytes.Length} bytes) -> {(ok ? "accepted (true)" : "refused (false): over the limit of 5 files or 3 MiB each")}");
    }
}
