namespace BugseePlugin.Internal.Safety;

/// <summary>
/// Workbook 3.7: an empty user identifier means "clear". Both platforms must end up with "no identifier" for both
/// <c>null</c> and <c>""</c>, whichever of them the native SDK would have stored verbatim. Not public API; the facade
/// will hide it.
/// </summary>
internal static class UserIdentifierMapping
{
    /// <summary>What to hand the native setter: <c>null</c> (no identifier) for null or empty, else the value.</summary>
    public static string? ToNative(string? identifier) => string.IsNullOrEmpty(identifier) ? null : identifier;

    /// <summary>What to hand back to the caller: <c>null</c> for null or empty.</summary>
    public static string? FromNative(string? nativeValue) => string.IsNullOrEmpty(nativeValue) ? null : nativeValue;
}
