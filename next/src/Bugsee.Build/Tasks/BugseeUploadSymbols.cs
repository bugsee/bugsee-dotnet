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
public sealed class BugseeUploadSymbols : Microsoft.Build.Utilities.Task, ICancelableTask
{
    private readonly System.Threading.CancellationTokenSource _cancel = new();

    /// <summary>Called by MSBuild on Ctrl+C or a cancelled job: stops the waiting upload and kills the spawned CLI.</summary>
    public void Cancel() => _cancel.Cancel();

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
    /// <summary>
    /// Default false: the upload is started as a detached background process and the build does NOT wait for it
    /// (workbook 16.12). True (or FailOnError, which needs the result) makes the build wait, bounded by TimeoutSeconds.
    /// </summary>
    public bool Wait { get; set; }
    /// <summary>The standalone tool (tools/Bugsee.SymbolTool) started for a detached upload. Name or absolute path.</summary>
    public string ToolPath { get; set; } = "bugsee-symbols";
    /// <summary>Where a detached upload writes its log (the build log only says it started). Empty: a file in the temp folder.</summary>
    public string LogFile { get; set; } = string.Empty;
    public bool DryRun { get; set; }
    public bool FailOnError { get; set; }
    public int TimeoutSeconds { get; set; } = ToolDefaults.DefaultTotalSeconds;
    public long MaxFileBytes { get; set; } = DiscoveryOptions.DefaultMaxFileBytes;

    // Test seams (not task parameters).
    internal IToolEnvironment? EnvironmentOverride { get; set; }
    internal UploadServices? ServicesOverride { get; set; }

    public override bool Execute()
    {
        var log = new MsBuildLog(Log, warnOnly: !FailOnError, codePrefix: "BSYM", quietWarnings: !FailOnError);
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

            var guardedServices = guarded;
            if (!Wait && !FailOnError && !DryRun)
            {
                return LaunchDetached(log, token, endpoint, kinds, types, guardedServices);
            }

            var request = new UploadRequest(
                new DiscoveryOptions(Roots.Select(r => r.ItemSpec).ToList(), Files.Select(f => f.ItemSpec).ToList(), kinds, MaxFileBytes),
                DryRun, endpoint, token, TransportKind.Cli,
                new CliContract(CliPath, NullIfEmpty(CliTokenEnvironmentVariable), NullIfEmpty(CliEndpointEnvironmentVariable)),
                null, types, new RetryPolicy(),
                TimeSpan.FromSeconds(ToolDefaults.DefaultAttemptSeconds), TimeSpan.FromSeconds(Math.Max(1, TimeoutSeconds)),
                AllowEmpty: true, StrictCredentials: false);

            var report = UploadService.RunAsync(request, guarded, log, _cancel.Token).GetAwaiter().GetResult();
            if (report.Exit == ToolExit.Ok || !FailOnError)
            {
                return true;
            }
            if (!Log.HasLoggedErrors)
            {
                // Returning false without an error is MSB4181 with no reason; name the outcome (a fixed enum name, no native text).
                log.Error("Symbol upload failed (" + report.Exit + "); see the messages above, or set BugseeSymbolUploadFailOnError=false to not fail the build.");
            }
            return false;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            log.Error(SafeText.Describe("Symbol upload", e));
            return !FailOnError;
        }
    }

    private bool LaunchDetached(IToolLog log, Secret token, string? endpoint, HashSet<SymbolKind> kinds, Dictionary<SymbolKind, string> types, UploadServices services)
    {
        // The same preflight as the in-process path: no token (or a placeholder) is one skip line and NOTHING is started.
        var early = UploadService.Preflight(token, endpoint, false, log, new UploadReport(), out var endpointUri);
        if (early != null)
        {
            return true;
        }

        // Refusals that need no discovery are reported in the build log, never only in the detached child's log file.
        if (string.IsNullOrWhiteSpace(CliTokenEnvironmentVariable) || string.IsNullOrWhiteSpace(CliEndpointEnvironmentVariable))
        {
            log.Error(UploadService.CliContractRefusal);
            return true;
        }
        // A missing upload type is NOT checked here against the configured kinds: like the waiting path, the child decides
        // after discovery, so a kind with no file on disk (dsym in a pdb-only project) needs no type. Its refusal is in
        // the child's log, whose path the build log prints.

        // Opening the log truncates it, so a log that is one of the symbol inputs is refused before the probe touches it.
        if (!string.IsNullOrWhiteSpace(LogFile) && SymbolTool.LogAliasesAnInput(System.IO.Path.GetFullPath(LogFile), Files.Select(f => System.IO.Path.GetFullPath(f.ItemSpec))))
        {
            log.Warn("The symbol upload was not started: the log file (BugseeSymbolUploadLog) must not be one of the symbol files.");
            return true;
        }
        var logFile = ResolveLog(string.IsNullOrWhiteSpace(LogFile) ? PrivateTempLog("bugsee-symbols-upload.log") : System.IO.Path.GetFullPath(LogFile));
        if (logFile == null)
        {
            log.Warn("The symbol upload was not started: no log file could be opened for it (set BugseeSymbolUploadLog, or BugseeSymbolUploadWait=true to upload from the build itself).");
            return true;
        }
        var args = new List<string> { "upload", "--allow-empty", "--log-file", logFile, "--max-bytes", MaxFileBytes.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "--timeout-seconds", Math.Max(1, TimeoutSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture), "--cli", CliPath };
        foreach (var r in Roots) { args.Add("--root"); args.Add(System.IO.Path.GetFullPath(r.ItemSpec)); }
        foreach (var f in Files) { args.Add("--file"); args.Add(System.IO.Path.GetFullPath(f.ItemSpec)); }
        foreach (var k in kinds) { args.Add("--kind"); args.Add(KindName(k)); }
        if (!string.IsNullOrWhiteSpace(CliTokenEnvironmentVariable)) { args.Add("--cli-token-env"); args.Add(CliTokenEnvironmentVariable); }
        if (!string.IsNullOrWhiteSpace(CliEndpointEnvironmentVariable)) { args.Add("--cli-endpoint-env"); args.Add(CliEndpointEnvironmentVariable); }
        foreach (var kv in types) { args.Add("--type"); args.Add(KindName(kv.Key) + "=" + kv.Value); }

        // The credential travels in the child's environment only: never on its command line, never in the build log.
        var env = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ToolDefaults.TokenEnvironmentVariable] = token.Reveal(),
            [ToolDefaults.EndpointEnvironmentVariable] = endpointUri!.ToString().TrimEnd('/'),
        };
        if (!services.Launcher.Start(new ProcessSpec(string.IsNullOrWhiteSpace(ToolPath) ? "bugsee-symbols" : ToolPath, args, env, endpointUri.ToString())))
        {
            log.Warn("The symbol upload was not started: the upload tool could not be launched (set BugseeSymbolsTool, or BugseeSymbolUploadWait=true to upload from the build itself).");
            return true;
        }
        log.Info("Symbol upload started in the background; the build does not wait for it. Its log: " + logFile);
        return true;
    }

    /// <summary>
    /// The log the child will write, decided HERE with the child's own rules (<see cref="SymbolTool.OpenLog"/>: the path,
    /// else a sibling when an earlier upload still holds it, else a fresh private temp directory), so the path the build
    /// log prints is the file the upload writes. The probe creates the file and releases it; the child opens that path.
    /// </summary>
    private static string? ResolveLog(string path)
    {
        using var probe = SymbolTool.OpenLog(path);
        return probe == null ? null : ((System.IO.FileStream)probe.BaseStream).Name;
    }

    /// <summary>A file in a freshly created, unpredictably named directory (mode 0700 on Unix), never a fixed name in the shared temp folder.</summary>
    private static string PrivateTempLog(string name) =>
        System.IO.Path.Combine(System.IO.Directory.CreateTempSubdirectory("bugsee-symbols-").FullName, name);

    private static string KindName(SymbolKind k) => k switch
    {
        SymbolKind.ManagedPdb => "pdb",
        SymbolKind.AppleDsym => "dsym",
        SymbolKind.AndroidMapping => "mapping",
        _ => "native",
    };

    private static string? NullIfEmpty(string s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
