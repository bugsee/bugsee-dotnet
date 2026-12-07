using System.Text.RegularExpressions;

namespace Bugsee.Playground.Core;

/// <summary>A Bugsee app token: a UUID. iOS and Android are separate Bugsee apps, so the Playground keeps one per platform.</summary>
public static class AppToken
{
    // Explicit hex classes and \z: Guid.TryParse also accepts braces and no hyphens, and "$" would allow a trailing newline.
    private static readonly Regex Uuid = new(
        @"\A[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\z", RegexOptions.CultureInvariant);

    public static bool IsValid(string? value) => value != null && Uuid.IsMatch(value.Trim());

    /// <summary>The trimmed, lower-case token. Throws <see cref="ArgumentException"/> when the value is not a UUID.</summary>
    public static string Normalize(string value)
    {
        if (!IsValid(value))
        {
            throw new ArgumentException("Not a Bugsee app token", nameof(value));
        }
        return value.Trim().ToLowerInvariant();
    }
}
