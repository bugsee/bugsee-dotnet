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

    public static QrParseResult Parse(string? raw) => throw new NotImplementedException();
}
