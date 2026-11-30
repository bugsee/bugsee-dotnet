using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Bugsee.Build.Discovery;

namespace Bugsee.Build.Upload;

internal enum AttemptKind
{
    Success,
    Transient,
    Auth,
    TooLarge,
    Permanent,
    FileError,
    /// <summary>The wire contract for this item is not known (see docs/build/README.md open questions).</summary>
    ContractOpen,
}

/// <summary>Outcome of ONE attempt. <see cref="Summary"/> is a safe, fixed-vocabulary text: never a body, URL or header.</summary>
internal sealed record AttemptResult(AttemptKind Kind, int? HttpStatus, TimeSpan? RetryAfter, string Summary)
{
    public static AttemptResult Ok(int? status = null) => new(AttemptKind.Success, status, null, "uploaded");
}

internal sealed record UploadItem(SymbolKind Kind, string Path, string Name, long Size, string? DebugId, bool IsDirectory, string? CliType);

internal interface IUploadTransport
{
    Task<AttemptResult> AttemptAsync(UploadItem item, CancellationToken ct);
}

internal enum TransportKind
{
    Cli,
    Http,
}

/// <summary>
/// Everything the workbook does not specify about the HTTP wire form, supplied by the caller and never defaulted:
/// the route (after the host, version included), the multipart field names and the credential header. An unset
/// contract refuses the run (docs/build/README.md, open questions).
/// </summary>
internal sealed record HttpContract(
    string Route,
    string FileField,
    string TokenHeader,
    string? TokenScheme = null,
    string? TypeField = null,
    string? DebugIdField = null);

/// <summary>
/// The upload CLI contract. Known from the workbook (16.18): <c>bugsee-cli debug-files upload --type T file</c>.
/// NOT known: the names of the environment variables that carry the token and the endpoint (16.11 mentions "the token
/// variable" without naming it), and the <c>--type</c> values for anything but source maps. Left null = refused.
/// </summary>
internal sealed record CliContract(string Executable, string? TokenEnvironmentVariable, string? EndpointEnvironmentVariable)
{
    public static readonly string[] FixedArguments = { "debug-files", "upload" };
    public const string TypeFlag = "--type";
}
