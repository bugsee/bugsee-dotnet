using BugseePlugin;

namespace Bugsee.Playground.Core;

/// <summary>Turns the text a person types on the Reports tab into the arguments of <c>ShowReport</c> / <c>Upload</c>.</summary>
public static class ReportInput
{
    private const string None = "(none)";
    private static readonly char[] LabelSeparators = { ',', ';', '\n', '\r' };

    /// <summary>The picker entries for the severity: "(none)" first, then every <see cref="BugseeSeverityLevel"/> name.</summary>
    public static IReadOnlyList<string> SeverityChoices { get; } =
        new[] { None }.Concat(Enum.GetNames(typeof(BugseeSeverityLevel))).ToArray();

    /// <summary>Splits on comma, semicolon or new line; trims; drops blanks and exact duplicates; keeps the order.</summary>
    public static IReadOnlyList<string> ParseLabels(string? text) =>
        (text ?? string.Empty).Split(LabelSeparators).Select(s => s.Trim()).Where(s => s.Length > 0).Distinct(StringComparer.Ordinal).ToArray();

    /// <summary>"(none)", blank, null or an unknown name give null (no severity); otherwise the level, case-insensitive.</summary>
    public static BugseeSeverityLevel? ParseSeverity(string? choice)
    {
        var name = choice?.Trim();
        if (string.IsNullOrEmpty(name) || name == None || char.IsDigit(name[0]))
        {
            return null;
        }
        return Enum.TryParse<BugseeSeverityLevel>(name, ignoreCase: true, out var level) && Enum.IsDefined(typeof(BugseeSeverityLevel), level) ? level : null;
    }

    /// <summary>Blank text gives null so the SDK shows its own empty field.</summary>
    public static string? NullIfBlank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;
}
