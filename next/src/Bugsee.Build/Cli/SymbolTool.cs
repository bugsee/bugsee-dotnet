using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bugsee.Build.Discovery;
using Bugsee.Build.Edit;
using Bugsee.Build.Safety;
using Bugsee.Build.Upload;

namespace Bugsee.Build;

/// <summary>
/// The command line, as a function so it can be tested: <c>bugsee-symbols discover|upload|edit</c>. The executable in
/// tools/Bugsee.SymbolTool only forwards to <see cref="Run(string[], TextWriter, TextWriter)"/>.
/// Exit codes are the numeric values of <see cref="ToolExit"/> (documented in docs/build/README.md).
/// </summary>
public static class SymbolTool
{
    public static int Run(string[] args, TextWriter output, TextWriter error) =>
        (int)RunCore(args, output, error, new ProcessEnvironment(), new UploadServices());

    internal static ToolExit RunCore(string[] args, TextWriter output, TextWriter error, IToolEnvironment env, UploadServices services)
    {
        var (parsed, problem) = Cli.ToolArguments.Parse(args);
        if (parsed == null)
        {
            error.WriteLine("error: " + problem);
            error.WriteLine("Run 'bugsee-symbols --help' for usage.");
            return ToolExit.Usage;
        }
        if (parsed.Help)
        {
            output.WriteLine(UsageText);
            return ToolExit.Ok;
        }

        var token = new Secret(env.Get(Cli.ToolDefaults.TokenEnvironmentVariable));
        StreamWriter? file = null;
        IToolLog sink = new TextWriterLog(output, error);
        if (parsed.LogFile != null)
        {
            if (LogAliasesAnInput(parsed))
            {
                // Opening the log truncates it: it must never be a file the command reads or edits.
                error.WriteLine("error: The log file must not be one of the command's input files.");
                return ToolExit.Usage;
            }
            file = OpenLog(parsed.LogFile);
            if (file == null)
            {
                error.WriteLine("error: The log file could not be opened.");
                return ToolExit.Usage;
            }
            sink = new TextWriterLog(file, file);
        }
        using var fileScope = file;
        var log = new RedactingLog(sink, token);
        try
        {
            return parsed.Command switch
            {
                "discover" => Discover(parsed, log),
                "upload" => Upload(parsed, env, token, services, log),
                _ => Edit(parsed, token, log),
            };
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // Last resort: the class name only, never the message (workbook 1.6).
            log.Error(SafeText.Describe("The command", e));
            return ToolExit.Refused;
        }
    }

    private static bool LogAliasesAnInput(Cli.ToolArguments a) =>
        LogAliasesAnInput(a.LogFile!, a.File != null ? a.Files.Append(a.File) : a.Files);

    /// <summary>Whether <paramref name="logFile"/> is (or links to) one of <paramref name="inputs"/>; shared with the task's detached launch, which opens the log first.</summary>
    internal static bool LogAliasesAnInput(string logFile, IEnumerable<string> inputs)
    {
        var log = TryResolveReal(logFile);
        if (log == null)
        {
            return false; // unresolvable: opening it fails on its own
        }
        var comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return inputs.Any(i => string.Equals(TryResolveReal(i), log, comparison));
    }

    /// <summary>An invalid path (empty, bad characters) aliases nothing; the command reports it inside its own boundary.</summary>
    private static string? TryResolveReal(string path)
    {
        try
        {
            return FileWalker.ResolveReal(path);
        }
        catch (Exception e) when (e is ArgumentException || e is NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>
    /// Opens the log exclusively (FileShare.None: the only mode .NET enforces on Unix as well as Windows; read it after the run ends); when another run still holds it (two builds of one project), a sibling
    /// <c>name.&lt;pid&gt;.log</c> is used instead so that upload is not dropped and the two runs' lines never interleave.
    /// </summary>
    internal static StreamWriter? OpenLog(string path)
    {
        // The directory is created first (a configured logs/bugsee/upload.log must not lose the upload); when the
        // path still cannot be opened, the same name in the temp directory is tried rather than dropping the upload.
        return OpenIn(path, FileMode.Create) ?? OpenInPrivateTemp(Path.GetFileName(path));
    }

    /// <summary>The fallback never uses a predictable name in the shared temp folder (a planted symlink there would be followed and truncated): it is a fresh private directory, and the file is created new.</summary>
    private static StreamWriter? OpenInPrivateTemp(string fileName)
    {
        try
        {
            var dir = Directory.CreateTempSubdirectory("bugsee-symbols-").FullName;
            return OpenIn(Path.Combine(dir, fileName), FileMode.CreateNew);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException)
        {
            return null;
        }
    }

    private static StreamWriter? OpenIn(string path, FileMode mode)
    {
        var dir = Path.GetDirectoryName(path) ?? "";
        var stem = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        var pid = System.Diagnostics.Process.GetCurrentProcess().Id;
        try
        {
            if (dir.Length > 0) Directory.CreateDirectory(dir);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException)
        {
            return null;
        }
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var candidate = attempt == 0 ? path : Path.Combine(dir, stem + "." + pid + (attempt == 1 ? "" : "." + attempt) + ext);
            try
            {
                return new StreamWriter(new FileStream(candidate, mode, FileAccess.Write, FileShare.None)) { AutoFlush = true };
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
            }
        }
        return null;
    }

    private static DiscoveryOptions Options(Cli.ToolArguments a) =>
        new(a.Roots, a.Files, a.Kinds, a.MaxBytes);

    private static ToolExit Discover(Cli.ToolArguments a, IToolLog log)
    {
        if (a.Roots.Count == 0 && a.Files.Count == 0)
        {
            log.Error("Give at least one --root or --file.");
            return ToolExit.Usage;
        }
        var result = SymbolDiscovery.Run(Options(a));
        foreach (var w in result.Warnings) log.Warn(w);
        foreach (var c in result.Included)
        {
            log.Info(c.Kind + "\t" + c.Name + "\t" + c.Size + "\t" + (c.DebugId ?? "-"));
        }
        foreach (var s in result.Skipped)
        {
            log.Info("skipped\t" + s.Kind + "\t" + s.Name + "\t" + s.Reason);
        }
        if (result.Included.Count == 0)
        {
            return a.AllowEmpty ? ToolExit.Ok : ToolExit.NothingFound;
        }
        return ToolExit.Ok;
    }

    private static ToolExit Upload(Cli.ToolArguments a, IToolEnvironment env, Secret token, UploadServices services, IToolLog log)
    {
        if (a.Roots.Count == 0 && a.Files.Count == 0)
        {
            log.Error("Give at least one --root or --file.");
            return ToolExit.Usage;
        }
        var endpoint = a.Endpoint ?? env.Get(Cli.ToolDefaults.EndpointEnvironmentVariable);
        var guarded = EndpointGuard.Apply(env, endpoint, services, a.DryRun || token.IsMissing, out var refusal);
        if (guarded == null)
        {
            log.Error(refusal!);
            return ToolExit.Refused;
        }
        services = guarded;

        HttpContract? http = null;
        if (a.HttpRoute != null && a.HttpFileField != null && a.HttpTokenHeader != null)
        {
            http = new HttpContract(a.HttpRoute, a.HttpFileField, a.HttpTokenHeader, a.HttpTokenScheme, a.HttpTypeField, a.HttpDebugIdField);
        }
        var cli = new CliContract(a.CliPath, a.CliTokenEnv, a.CliEndpointEnv);

        var request = new UploadRequest(
            Options(a), a.DryRun, endpoint, token,
            a.Transport == "http" ? TransportKind.Http : TransportKind.Cli,
            cli, http, a.Types,
            new RetryPolicy(a.Attempts),
            TimeSpan.FromSeconds(a.AttemptSeconds), TimeSpan.FromSeconds(a.TotalSeconds),
            a.AllowEmpty, a.Strict);

        var report = UploadService.RunAsync(request, services, log, CancellationToken.None).GetAwaiter().GetResult();
        return report.Exit;
    }

    private static ToolExit Edit(Cli.ToolArguments a, Secret token, IToolLog log)
    {
        if (a.File == null)
        {
            log.Error("edit needs --file <project file>.");
            return ToolExit.Usage;
        }
        var options = a.Disable ? new SymbolsOptions(false, a.EditKinds) : new SymbolsOptions(true, a.EditKinds);
        var action = a.Disable ? EditAction.Remove : EditAction.Apply;
        // "edit" applies the block; "edit --disable" removes it (the reversible opt-out).
        var outcome = ProjectFileEditor.Run(a.File, action, options, a.DryRun, token);
        log.Info(outcome.Note);
        foreach (var l in outcome.RemovedLines) log.Info("- " + l);
        foreach (var l in outcome.AddedLines) log.Info("+ " + l);
        return outcome.Status == EditStatus.Refused ? ToolExit.Refused : ToolExit.Ok;
    }

    internal const string UsageText =
@"bugsee-symbols: find and upload Bugsee symbol files, and edit a project file safely.

  bugsee-symbols discover --root DIR [--root DIR ...] [--file PATH ...] [--kind pdb|dsym|mapping|native ...] [--max-bytes N]
  bugsee-symbols upload   --root DIR ... [--file PATH ...] [--kind ...] [--dry-run] [--endpoint URL]
                          [--transport cli|http] [--cli PATH --cli-token-env NAME --cli-endpoint-env NAME]
                          [--type kind=cliType ...] [--log-file PATH] [--attempts N] [--timeout-seconds N] [--strict] [--allow-empty]
  bugsee-symbols edit     --file PROJECT.csproj [--kinds pdb;dsym;mapping] [--disable] [--dry-run]

The app token is read from the BUGSEE_APP_TOKEN environment variable only, never from an argument.
The endpoint (without an API version) comes from --endpoint or BUGSEE_ENDPOINT.
Exit codes: 0 ok, 1 usage, 2 refused, 3 nothing found, 4 an upload failed, 5 token rejected,
            6 retries exhausted, 7 file problem, 8 time budget spent.";
}
