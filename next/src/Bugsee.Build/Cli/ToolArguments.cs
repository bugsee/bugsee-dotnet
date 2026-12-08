using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Bugsee.Build.Discovery;

namespace Bugsee.Build.Cli;

internal sealed class ToolArguments
{
    public string Command { get; set; } = string.Empty;
    public List<string> Roots { get; } = new();
    public List<string> Files { get; } = new();
    public HashSet<SymbolKind> Kinds { get; } = new();
    public string? Endpoint { get; set; }
    public string Transport { get; set; } = "cli";
    public string CliPath { get; set; } = "bugsee-cli";
    public string? CliTokenEnv { get; set; }
    public string? CliEndpointEnv { get; set; }
    public string? HttpRoute { get; set; }
    public string? HttpFileField { get; set; }
    public string? HttpTokenHeader { get; set; }
    public string? HttpTokenScheme { get; set; }
    public string? HttpTypeField { get; set; }
    public string? HttpDebugIdField { get; set; }
    public Dictionary<SymbolKind, string> Types { get; } = new();
    public bool DryRun { get; set; }
    public bool AllowEmpty { get; set; }
    public bool Strict { get; set; }
    public long MaxBytes { get; set; } = DiscoveryOptions.DefaultMaxFileBytes;
    public int Attempts { get; set; } = 3;
    public int TotalSeconds { get; set; } = ToolDefaults.DefaultTotalSeconds;
    public int AttemptSeconds { get; set; } = ToolDefaults.DefaultAttemptSeconds;
    // edit
    public string? File { get; set; }
    public string? EditKinds { get; set; }
    public bool Disable { get; set; }
    public bool Help { get; set; }
    /// <summary>When set, all output goes to this file and nothing to the console (the detached launch).</summary>
    public string? LogFile { get; set; }

    public static (ToolArguments? Args, string? Error) Parse(IReadOnlyList<string> argv)
    {
        var a = new ToolArguments();
        if (argv.Count == 0)
        {
            return (null, "A command is required: discover, upload or edit.");
        }
        a.Command = argv[0];
        if (a.Command is "-h" or "--help" or "help")
        {
            a.Help = true;
            return (a, null);
        }
        if (a.Command is not ("discover" or "upload" or "edit"))
        {
            return (null, "Unknown command (expected discover, upload or edit).");
        }

        for (var i = 1; i < argv.Count; i++)
        {
            var raw = argv[i];
            string name = raw;
            string? inline = null;
            var eq = raw.IndexOf('=');
            if (raw.StartsWith("--", StringComparison.Ordinal) && eq > 0)
            {
                name = raw.Substring(0, eq);
                inline = raw.Substring(eq + 1);
            }

            string? Value()
            {
                if (inline != null) return inline;
                // A separate token that is itself an option is never taken as the value: "--x --dry-run" must not
                // silently drop --dry-run. A literal value starting with "--" can still be given inline (--x=--v).
                if (i + 1 < argv.Count && !argv[i + 1].StartsWith("--", StringComparison.Ordinal)) return argv[++i];
                return null;
            }

            string? v;
            switch (name)
            {
                case "--token":
                case "--app-token":
                case "--secret":
                    // The credential is read from the environment only: a command line is visible to every process
                    // on the machine and is printed by build logs.
                    return (null, "A token is never taken from the command line; set the " + ToolDefaults.TokenEnvironmentVariable + " environment variable.");
                case "--root": if ((v = Value()) == null) return Missing(name); a.Roots.Add(v); break;
                case "--file": if ((v = Value()) == null) return Missing(name); if (a.Command == "edit") a.File = v; else a.Files.Add(v); break;
                case "--kind":
                    if ((v = Value()) == null) return Missing(name);
                    if (!TryKind(v, out var kind)) return (null, "--kind must be one of: pdb, dsym, mapping, native.");
                    a.Kinds.Add(kind);
                    break;
                case "--endpoint": if ((v = Value()) == null) return Missing(name); a.Endpoint = v; break;
                case "--transport":
                    if ((v = Value()) == null) return Missing(name);
                    if (v != "cli" && v != "http") return (null, "--transport must be cli or http.");
                    a.Transport = v;
                    break;
                case "--cli": if ((v = Value()) == null) return Missing(name); a.CliPath = v; break;
                case "--cli-token-env": if ((v = Value()) == null) return Missing(name); a.CliTokenEnv = v; break;
                case "--cli-endpoint-env": if ((v = Value()) == null) return Missing(name); a.CliEndpointEnv = v; break;
                case "--http-route": if ((v = Value()) == null) return Missing(name); a.HttpRoute = v; break;
                case "--http-file-field": if ((v = Value()) == null) return Missing(name); a.HttpFileField = v; break;
                case "--http-token-header": if ((v = Value()) == null) return Missing(name); a.HttpTokenHeader = v; break;
                case "--http-token-scheme": if ((v = Value()) == null) return Missing(name); a.HttpTokenScheme = v; break;
                case "--http-type-field": if ((v = Value()) == null) return Missing(name); a.HttpTypeField = v; break;
                case "--http-debug-id-field": if ((v = Value()) == null) return Missing(name); a.HttpDebugIdField = v; break;
                case "--type":
                    if ((v = Value()) == null) return Missing(name);
                    var parts = v.Split('=', 2);
                    if (parts.Length != 2 || !TryKind(parts[0], out var tk) || parts[1].Length == 0 || parts[1].StartsWith('-'))
                        return (null, "--type must look like kind=cliType, kind one of: pdb, dsym, mapping, native.");
                    a.Types[tk] = parts[1];
                    break;
                case "--log-file": if ((v = Value()) == null) return Missing(name); a.LogFile = v; break;
                case "--dry-run": a.DryRun = true; break;
                case "--allow-empty": a.AllowEmpty = true; break;
                case "--strict": a.Strict = true; break;
                case "--disable": a.Disable = true; break;
                case "--kinds": if ((v = Value()) == null) return Missing(name); a.EditKinds = v; break;
                case "--max-bytes":
                    if ((v = Value()) == null || !long.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var mb) || mb <= 0) return (null, "--max-bytes needs a positive integer.");
                    a.MaxBytes = mb;
                    break;
                case "--attempts":
                    if ((v = Value()) == null || !int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var at) || at < 1 || at > 10) return (null, "--attempts needs an integer from 1 to 10.");
                    a.Attempts = at;
                    break;
                case "--timeout-seconds":
                    if ((v = Value()) == null || !int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var ts) || ts < 1) return (null, "--timeout-seconds needs a positive integer.");
                    a.TotalSeconds = ts;
                    break;
                case "--attempt-timeout-seconds":
                    if ((v = Value()) == null || !int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var ats) || ats < 1) return (null, "--attempt-timeout-seconds needs a positive integer.");
                    a.AttemptSeconds = ats;
                    break;
                case "-h":
                case "--help":
                    a.Help = true;
                    break;
                default:
                    // The option text is echoed back only if it is a plain option name, never a value.
                    return (null, "Unknown option for '" + a.Command + "'. Run with --help.");
            }
        }

        if (a.Kinds.Count == 0 && a.Command != "edit")
        {
            a.Kinds.Add(SymbolKind.ManagedPdb);
            a.Kinds.Add(SymbolKind.AppleDsym);
            a.Kinds.Add(SymbolKind.AndroidMapping);
        }
        return (a, null);
    }

    public static bool TryKind(string text, out SymbolKind kind)
    {
        switch (text)
        {
            case "pdb": kind = SymbolKind.ManagedPdb; return true;
            case "dsym": kind = SymbolKind.AppleDsym; return true;
            case "mapping": kind = SymbolKind.AndroidMapping; return true;
            case "native": kind = SymbolKind.NativeSymbols; return true;
            default: kind = default; return false;
        }
    }

    private static (ToolArguments?, string?) Missing(string name) => (null, name + " needs a value.");
}
