using System.Text.Json.Nodes;

namespace Bugsee.Playground.Core;

/// <summary>
/// The optional <c>bugsee.config.json</c> embedded at build time (gitignored; <c>bugsee.config.example.json</c> shows the shape with placeholders). It only
/// prefills Setup and feeds the token-mismatch warning; the person can always overwrite it. Read tolerantly: anything unusable is empty.
/// </summary>
public sealed class BuildTimeConfig
{
    public static BuildTimeConfig Empty { get; } = new();

    public string IosToken { get; private init; } = string.Empty;
    public string AndroidToken { get; private init; } = string.Empty;
    public string Endpoint { get; private init; } = string.Empty;

    public bool HasAnything => IosToken.Length > 0 || AndroidToken.Length > 0 || Endpoint.Length > 0;

    public string TokenFor(PlaygroundPlatform platform) => platform == PlaygroundPlatform.Ios ? IosToken : AndroidToken;

    public static BuildTimeConfig Parse(string? json)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(json) || JsonNode.Parse(json) is not JsonObject root)
            {
                return Empty;
            }
            return new BuildTimeConfig
            {
                IosToken = Token(root["iosToken"]),
                AndroidToken = Token(root["androidToken"]),
                Endpoint = Str(root["endpoint"])?.Trim() ?? string.Empty,
            };
        }
        catch (System.Text.Json.JsonException)
        {
            return Empty;
        }
    }

    private static string Token(JsonNode? n) => Str(n) is { } s && AppToken.IsValid(s) ? AppToken.Normalize(s) : string.Empty;

    private static string? Str(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
}
