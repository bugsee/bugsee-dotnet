using System;
using System.Collections.Generic;
using System.Linq;
using Bugsee.Build.Cli;
using Bugsee.Build.Discovery;
using Bugsee.Build.Safety;
using Bugsee.Build.Upload;
using Microsoft.Build.Framework;

namespace Bugsee.Build.Tasks;

/// <summary>
/// Uploads symbol files after a build. By design:
///  - there is NO token parameter: the credential is read here, from the environment variable NAMED by
///    <see cref="TokenEnvironmentVariable"/>, so it never appears as a task parameter or property that a binary log,
///    a diagnostic-verbosity log or a CI log would record (the tests fail if a parameter is added that looks like one);
///  - it never fails the build unless <see cref="FailOnError"/> is set (workbook 16.18);
///  - it only uploads files found under <see cref="Roots"/> (and the explicit <see cref="Files"/>).
/// The transport is the upload CLI; see docs/build/README.md for what is not specified and therefore not guessed.
/// </summary>
public sealed class BugseeUploadSymbols : Microsoft.Build.Utilities.Task
{
    public ITaskItem[] Roots { get; set; } = Array.Empty<ITaskItem>();
    public ITaskItem[] Files { get; set; } = Array.Empty<ITaskItem>();
    /// <summary>';'-separated: pdb, dsym, mapping, native.</summary>
    public string Kinds { get; set; } = "pdb;dsym;mapping";
    /// <summary>The endpoint WITHOUT an API version. Empty: read from BUGSEE_ENDPOINT.</summary>
    public string Endpoint { get; set; } = string.Empty;
    /// <summary>The NAME of the environment variable that holds the token (never the token).</summary>
    public string TokenEnvironmentVariable { get; set; } = ToolDefaults.TokenEnvironmentVariable;
    public string CliPath { get; set; } = "bugsee-cli";
    /// <summary>Names of the environment variables the CLI reads (not specified by the workbook; empty = refuse).</summary>
    public string CliTokenEnvironmentVariable { get; set; } = string.Empty;
    public string CliEndpointEnvironmentVariable { get; set; } = string.Empty;
    /// <summary>Items named by kind (pdb, dsym, mapping, native) whose Type metadata is the CLI --type value.</summary>
    public ITaskItem[] UploadTypes { get; set; } = Array.Empty<ITaskItem>();
    public bool DryRun { get; set; }
    public bool FailOnError { get; set; }
    public int TimeoutSeconds { get; set; } = ToolDefaults.DefaultTotalSeconds;
    public long MaxFileBytes { get; set; } = DiscoveryOptions.DefaultMaxFileBytes;

    // Test seams (not task parameters).
    internal IToolEnvironment? EnvironmentOverride { get; set; }
    internal UploadServices? ServicesOverride { get; set; }

    public override bool Execute()
    {
        var log = new MsBuildLog(Log, warnOnly: !FailOnError, codePrefix: "BSYM");
        var env = EnvironmentOverride ?? new ProcessEnvironment();
        try
        {
            var kinds = new HashSet<SymbolKind>();
            foreach (var k in (Kinds ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!ToolArguments.TryKind(k, out var kind))
                {
                    log.Error("Kinds holds an unknown entry; use pdb, dsym, mapping or native.");
                    return !FailOnError;
                }
                kinds.Add(kind);
            }

            var types = new Dictionary<SymbolKind, string>();
            foreach (var item in UploadTypes)
            {
                var t = item.GetMetadata("Type");
                if (ToolArguments.TryKind(item.ItemSpec, out var kind) && !string.IsNullOrWhiteSpace(t) && !t.StartsWith('-'))
                {
                    types[kind] = t;
                }
            }

            var token = new Secret(env.Get(string.IsNullOrWhiteSpace(TokenEnvironmentVariable) ? ToolDefaults.TokenEnvironmentVariable : TokenEnvironmentVariable));
            var endpoint = string.IsNullOrWhiteSpace(Endpoint) ? env.Get(ToolDefaults.EndpointEnvironmentVariable) : Endpoint;
            var guarded = EndpointGuard.Apply(env, endpoint, ServicesOverride ?? new UploadServices(), DryRun || token.IsMissing, out var refusal);
            if (guarded == null)
            {
                log.Error(refusal!);
                return !FailOnError;
            }

            var request = new UploadRequest(
                new DiscoveryOptions(Roots.Select(r => r.ItemSpec).ToList(), Files.Select(f => f.ItemSpec).ToList(), kinds, MaxFileBytes),
                DryRun, endpoint, token, TransportKind.Cli,
                new CliContract(CliPath, NullIfEmpty(CliTokenEnvironmentVariable), NullIfEmpty(CliEndpointEnvironmentVariable)),
                null, types, new RetryPolicy(),
                TimeSpan.FromSeconds(ToolDefaults.DefaultAttemptSeconds), TimeSpan.FromSeconds(Math.Max(1, TimeoutSeconds)),
                AllowEmpty: true, StrictCredentials: false);

            var report = UploadService.RunAsync(request, guarded, log, System.Threading.CancellationToken.None).GetAwaiter().GetResult();
            return report.Exit == ToolExit.Ok || !FailOnError;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            log.Error(SafeText.Describe("Symbol upload", e));
            return !FailOnError;
        }
    }

    private static string? NullIfEmpty(string s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
