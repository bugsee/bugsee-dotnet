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
        throw new NotImplementedException();
    }

    public ValueTask OnAfterReportCreatedAsync(IBugseeReportProxy report, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
}
