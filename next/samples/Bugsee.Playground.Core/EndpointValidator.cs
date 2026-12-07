namespace Bugsee.Playground.Core;

public enum EndpointError
{
    NotAbsoluteUrl,
    UnsupportedScheme,
    InsecureHttp,
    HasCredentials,
    HasQueryOrFragment,
    HasApiVersion,
}

public sealed class EndpointResult
{
    public bool Ok { get; init; }

    /// <summary>The normalised endpoint, or null for the Bugsee cloud (empty input) and for a failure.</summary>
    public string? Endpoint { get; init; }

    public EndpointError? Error { get; init; }
    public string? Message { get; init; }
}

/// <summary>Validates the optional Setup endpoint: https only (http for loopback), no credentials, no API version.</summary>
public static class EndpointValidator
{
    public static EndpointResult Validate(string? raw) => throw new NotImplementedException();
}
