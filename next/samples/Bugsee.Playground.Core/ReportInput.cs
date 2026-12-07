using BugseePlugin;

namespace Bugsee.Playground.Core;

/// <summary>Turns the text a person types on the Reports tab into the arguments of <c>ShowReport</c> / <c>Upload</c>.</summary>
public static class ReportInput
{
    /// <summary>The picker entries for the severity: "(none)" first, then every <see cref="BugseeSeverityLevel"/> name.</summary>
    public static IReadOnlyList<string> SeverityChoices => throw new NotImplementedException();

    /// <summary>Splits on comma, semicolon or new line; trims; drops blanks and exact duplicates; keeps the order.</summary>
    public static IReadOnlyList<string> ParseLabels(string? text) => throw new NotImplementedException();

    /// <summary>"(none)", blank, null or an unknown name give null (no severity); otherwise the level, case-insensitive.</summary>
    public static BugseeSeverityLevel? ParseSeverity(string? choice) => throw new NotImplementedException();

    /// <summary>Blank text gives null so the SDK shows its own empty field.</summary>
    public static string? NullIfBlank(string? text) => throw new NotImplementedException();
}
