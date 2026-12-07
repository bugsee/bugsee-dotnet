namespace Bugsee.Playground.Core;

public enum QrError
{
    NotAppToken,
}

/// <summary>The outcome of parsing a scanned QR payload: a token, or a typed failure.</summary>
public sealed class QrParseResult
{
    public bool Ok { get; init; }
    public string? Token { get; init; }
    public QrError? Error { get; init; }
    public string? Message { get; init; }
}

/// <summary>The dashboard QR payload is exactly <c>BGSAPT:&lt;uuid&gt;</c>; anything else is rejected.</summary>
public static class QrPayload
{
    public const string NotAppTokenMessage = "Not a Bugsee app token";

    private const string Prefix = "BGSAPT:";

    public static QrParseResult Parse(string? raw)
    {
        // The prefix is case-sensitive; the uuid after it is validated (and lower-cased) by AppToken, with no inner whitespace.
        var trimmed = raw?.Trim();
        if (trimmed != null && trimmed.StartsWith(Prefix, StringComparison.Ordinal))
        {
            var candidate = trimmed.Substring(Prefix.Length);
            if (AppToken.IsValid(candidate) && candidate == candidate.Trim())
            {
                return new QrParseResult { Ok = true, Token = AppToken.Normalize(candidate) };
            }
        }
        return new QrParseResult { Ok = false, Error = QrError.NotAppToken, Message = NotAppTokenMessage };
    }
}
