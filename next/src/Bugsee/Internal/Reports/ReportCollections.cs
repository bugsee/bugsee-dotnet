using System;
using System.Collections.Generic;
using System.Linq;

namespace BugseePlugin.Internal.Reports;

/// <summary>The only label operation the report proxy needs: an atomic replace (Android setLabels, iOS replaceLabels:).</summary>
internal interface IReportLabelWriter
{
    void ReplaceLabels(IReadOnlyList<string> labels);
}

/// <summary>Label and display-id value rules for the report proxy. Not public API; the facade will hide it.</summary>
internal static class ReportCollections
{
    /// <summary>
    /// Sets the labels atomically (workbook 8.4.5): validates everything first, then makes exactly ONE replace call.
    /// There is deliberately no clear or add on <see cref="IReportLabelWriter"/>, so clear-then-add cannot be written.
    /// A null or empty element refuses the whole set before anything is written; duplicates collapse, order is kept.
    /// </summary>
    public static void SetLabels(IReportLabelWriter writer, IEnumerable<string?> labels)
    {
        if (writer == null) throw new ArgumentNullException(nameof(writer));
        if (labels == null) throw new ArgumentNullException(nameof(labels));

        var validated = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var label in labels)
        {
            if (string.IsNullOrEmpty(label))
            {
                throw new ArgumentException("Labels must not be null or empty.", nameof(labels));
            }
            if (seen.Add(label))
            {
                validated.Add(label);
            }
        }
        writer.ReplaceLabels(validated);
    }

    /// <summary>
    /// Screenshot display ids as the SDKs list them: ascending (8.4.3). Both SDKs sort, Android builds before 7.3.0 did
    /// not, so the wrapper sorts regardless. Duplicates collapse.
    /// </summary>
    public static IReadOnlyList<int> NormalizeScreenshotDisplayIds(IEnumerable<int> ids)
    {
        if (ids == null) throw new ArgumentNullException(nameof(ids));
        return ids.Distinct().OrderBy(i => i).ToArray();
    }
}
