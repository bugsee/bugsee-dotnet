using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Bugsee.Build.Discovery;
using Bugsee.Build.Safety;

namespace Bugsee.Build.Upload;

internal sealed record UploadRequest(
    DiscoveryOptions Discovery,
    bool DryRun,
    string? Endpoint,
    Secret Token,
    TransportKind Transport,
    CliContract? Cli,
    HttpContract? Http,
    IReadOnlyDictionary<SymbolKind, string> TypeMap,
    RetryPolicy Retry,
    TimeSpan AttemptTimeout,
    TimeSpan TotalBudget,
    bool AllowEmpty,
    bool StrictCredentials);

/// <summary>Replaceable collaborators. Tests supply fakes; nothing real is created unless asked for.</summary>
internal sealed class UploadServices
{
    public Func<HttpMessageHandler> HttpHandlerFactory { get; init; } = HttpTransportFactory.CreateHandler;
    public IProcessRunner ProcessRunner { get; init; } = new SystemProcessRunner();
    public IDelayer Delayer { get; init; } = new RealDelayer();
    public Func<double>? Random { get; init; }
    public TimeProvider Time { get; init; } = TimeProvider.System;
}

internal sealed class UploadReport
{
    public ToolExit Exit { get; set; } = ToolExit.Ok;
    public DiscoveryResult Discovery { get; set; } = new();
    public List<UploadOutcome> Outcomes { get; } = new();
    /// <summary>A refusal or skip reason for the run as a whole (safe text), if any.</summary>
    public string? RunNote { get; set; }
    public bool Skipped { get; set; }
}

internal static class UploadService
{
    public static async Task<UploadReport> RunAsync(UploadRequest request, UploadServices services, IToolLog rawLog, CancellationToken ct)
    {
        var log = new RedactingLog(rawLog, request.Token);
        var report = new UploadReport();

        var discovery = SymbolDiscovery.Run(request.Discovery);
        report.Discovery = discovery;
        LogDiscovery(discovery, log);

        var fileProblem = discovery.Skipped.Any(IsFileProblem);
        if (discovery.Skipped.Any(s => s.Reason is SkipReason.MissingExplicitFile or SkipReason.UnrecognizedExplicitFile))
        {
            report.Exit = ToolExit.FileProblem;
            report.RunNote = "a file that was named explicitly could not be used";
            return report;
        }
        if (discovery.Included.Count == 0)
        {
            report.Exit = fileProblem ? ToolExit.FileProblem : request.AllowEmpty ? ToolExit.Ok : ToolExit.NothingFound;
            report.RunNote = "no symbol files were found";
            log.Warn("No symbol files were found under the given roots.");
            return report;
        }

        var items = discovery.Included
            .Select(c => new UploadItem(c.Kind, c.Path, c.Name, c.Size, c.DebugId, c.IsDirectory,
                request.TypeMap.TryGetValue(c.Kind, out var t) ? t : null))
            .ToList();

        if (request.DryRun)
        {
            foreach (var i in items)
            {
                log.Info("Would upload " + i.Kind + " '" + i.Name + "' (" + i.Size.ToString(CultureInfo.InvariantCulture) + " bytes)"
                         + (i.CliType == null ? " [no upload type configured]" : string.Empty) + ".");
            }
            log.Info("Dry run: nothing was uploaded.");
            if (fileProblem)
            {
                report.Exit = ToolExit.FileProblem;
            }
            return report;
        }

        // ---- preflight: everything that must be true before a credential leaves the machine ----
        // No token at all is the normal state of a machine that does not upload: a quiet skip, decided BEFORE the
        // endpoint is judged, so an unconfigured developer machine never sees a configuration warning (16.18).
        var tokenState = TokenPolicy.Classify(request.Token);
        if (tokenState == TokenState.Missing)
        {
            return SkipOrRefuse(report, log, request, "No app token is configured; symbol upload was skipped.");
        }
        var endpoint = EndpointPolicy.Parse(request.Endpoint);
        if (endpoint.Endpoint == null)
        {
            return Refuse(report, log, endpoint.Refusal!);
        }
        if (tokenState == TokenState.Placeholder && !EndpointPolicy.IsDead(endpoint.Endpoint))
        {
            return SkipOrRefuse(report, log, request, "The app token looks like a placeholder; symbol upload was skipped (a placeholder is never sent to a live endpoint).");
        }

        IUploadTransport transport;
        if (request.Transport == TransportKind.Http)
        {
            if (request.Http == null)
            {
                return Refuse(report, log, "The HTTP request contract (route, file field, token header) is not configured; it is not specified by the workbook and is not guessed.");
            }
            transport = new HttpUploadTransport(services.HttpHandlerFactory(), endpoint.Endpoint, request.Token, request.Http, services.Time);
        }
        else
        {
            if (request.Cli == null || request.Cli.TokenEnvironmentVariable == null || request.Cli.EndpointEnvironmentVariable == null)
            {
                return Refuse(report, log, "The upload CLI contract (executable and the token and endpoint environment variable names) is not configured; the names are not specified by the workbook and are not guessed.");
            }
            transport = new CliUploadTransport(services.ProcessRunner, request.Cli, endpoint.Endpoint, request.Token);
        }

        var missingType = items.Where(i => i.CliType == null && request.Transport == TransportKind.Cli).Select(i => i.Kind).Distinct().ToList();
        if (missingType.Count > 0)
        {
            return Refuse(report, log, "No upload type is configured for: " + string.Join(", ", missingType) + ". Only the source-map type is known from the workbook; configure the others explicitly.");
        }

        // ---- upload ----
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(request.TotalBudget);
        var runner = new UploadRunner(transport, request.Retry, request.AttemptTimeout, services.Delayer, services.Random);
        foreach (var item in items)
        {
            var outcome = await runner.RunAsync(item, budget.Token).ConfigureAwait(false);
            report.Outcomes.Add(outcome);
            if (outcome.Status == UploadStatus.Uploaded)
            {
                log.Info("Uploaded " + item.Kind + " '" + item.Name + "'.");
            }
            else
            {
                log.Warn("Upload of " + item.Kind + " '" + item.Name + "' failed: " + outcome.Summary + ".");
            }
            if (outcome.Status is UploadStatus.AuthRejected or UploadStatus.TimedOut)
            {
                // Do not keep sending a rejected credential, and do not outlive the budget.
                var rest = items.Count - report.Outcomes.Count;
                if (rest > 0)
                {
                    log.Warn(rest.ToString(CultureInfo.InvariantCulture) + " remaining file(s) were not attempted.");
                }
                break;
            }
        }

        report.Exit = ExitFor(report.Outcomes);
        if (fileProblem && report.Exit is ToolExit.Ok or ToolExit.PartialFailure)
        {
            // Something the user expected to be uploaded was dropped (too large, stale, unreadable, or named explicitly).
            report.Exit = ToolExit.FileProblem;
        }
        return report;
    }

    /// <summary>A skip that means the run uploads less than the user expects, as opposed to an ordinary "not a symbol file".</summary>
    internal static bool IsFileProblem(SkippedItem s) =>
        s.Explicit || s.Reason is SkipReason.TooLarge or SkipReason.StalePdb or SkipReason.UnreadableFile
            or SkipReason.MissingExplicitFile or SkipReason.UnrecognizedExplicitFile;

    internal static ToolExit ExitFor(IReadOnlyList<UploadOutcome> outcomes)
    {
        bool Has(UploadStatus s) => outcomes.Any(o => o.Status == s);
        if (Has(UploadStatus.AuthRejected)) return ToolExit.AuthRejected;
        if (Has(UploadStatus.TimedOut)) return ToolExit.TimedOut;
        if (Has(UploadStatus.TransientExhausted)) return ToolExit.TransientExhausted;
        if (Has(UploadStatus.TooLarge) || Has(UploadStatus.FileError)) return ToolExit.FileProblem;
        if (Has(UploadStatus.ContractOpen)) return ToolExit.Refused;
        if (outcomes.Any(o => o.Status != UploadStatus.Uploaded)) return ToolExit.PartialFailure;
        return ToolExit.Ok;
    }

    private static UploadReport Refuse(UploadReport report, IToolLog log, string message)
    {
        report.Exit = ToolExit.Refused;
        report.RunNote = message;
        log.Error(message);
        return report;
    }

    private static UploadReport SkipOrRefuse(UploadReport report, IToolLog log, UploadRequest request, string message)
    {
        report.Skipped = true;
        report.RunNote = message;
        if (request.StrictCredentials)
        {
            report.Exit = ToolExit.Refused;
            log.Error(message);
        }
        else
        {
            log.Info(message);
        }
        return report;
    }

    private static void LogDiscovery(DiscoveryResult d, IToolLog log)
    {
        foreach (var w in d.Warnings)
        {
            log.Warn(w);
        }
        foreach (var c in d.Included)
        {
            foreach (var n in c.Notes)
            {
                log.Warn("'" + c.Name + "': " + n + ".");
            }
        }
        foreach (var s in d.Skipped)
        {
            var text = "Skipped " + s.Kind + " '" + s.Name + "': " + s.Reason + ".";
            if (IsFileProblem(s)) { log.Warn(text); } else { log.Info(text); }
        }
        if (d.Truncated)
        {
            log.Warn("A root held more entries than the search limit; the search stopped early.");
        }
    }
}
