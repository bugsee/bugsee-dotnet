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
    public static IReadOnlyList<bool> Evaluate(IEnumerable<int> sizes) => throw new NotImplementedException();
}

/// <summary>Edits an <see cref="IBugseeExtendedReport"/> the way a person would in a <c>CreateReport</c> callback, and says what each edit does.</summary>
public static class ReportEditor
{
    public static void Apply(IBugseeExtendedReport report, ReportEditKind edits, Action<string> log) => throw new NotImplementedException();
}
