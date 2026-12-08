using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Bugsee.Build.Upload;

internal sealed record ResolvedCommand(string FileName, IReadOnlyList<string> Arguments, string? RawArguments);

/// <summary>
/// Windows cannot start an npm-style "bugsee-cli.cmd" by its bare name with UseShellExecute=false: CreateProcess only
/// finds .exe. This resolves the name through PATH and PATHEXT and, for a .cmd/.bat, runs it through cmd.exe /c with
/// every argument quoted; an argument that cmd.exe would still interpret inside quotes (a quote, %, a line break) makes
/// the resolution refuse (null) rather than guess. Pure and parameterised so it is testable on any OS.
/// </summary>
internal static class ExecutableResolver
{
    private const string DefaultPathExt = ".COM;.EXE;.BAT;.CMD";

    public static ResolvedCommand? ResolveForCurrentOs(string executable, IReadOnlyList<string> arguments) =>
        Resolve(executable, arguments, OperatingSystem.IsWindows(),
            Environment.GetEnvironmentVariable("PATH"), Environment.GetEnvironmentVariable("PATHEXT"),
            Environment.GetEnvironmentVariable("ComSpec"), File.Exists);

    public static ResolvedCommand? Resolve(string executable, IReadOnlyList<string> arguments, bool windows,
        string? pathVariable, string? pathExt, string? comSpec, Func<string, bool> fileExists)
    {
        var unchanged = new ResolvedCommand(executable, arguments, null);
        if (!windows || string.IsNullOrWhiteSpace(executable))
        {
            return unchanged;
        }

        var found = FindWindows(executable.Trim('"'), pathVariable, pathExt, fileExists);
        if (found == null)
        {
            return unchanged;
        }
        var ext = ExtensionOf(found);
        if (!ext.Equals(".cmd", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".bat", StringComparison.OrdinalIgnoreCase))
        {
            return new ResolvedCommand(found, arguments, null);
        }

        var line = new StringBuilder();
        if (!TryQuote(found, line))
        {
            return null;
        }
        foreach (var a in arguments)
        {
            line.Append(' ');
            if (!TryQuote(a, line))
            {
                return null;
            }
        }
        // /d: no AutoRun; /v:off: no delayed expansion of '!'; /s: strip exactly the outer pair of quotes added here.
        var cmd = string.IsNullOrWhiteSpace(comSpec) ? "cmd.exe" : comSpec;
        return new ResolvedCommand(cmd, Array.Empty<string>(), "/d /v:off /s /c \"" + line + "\"");
    }

    private static string? FindWindows(string name, string? pathVariable, string? pathExt, Func<string, bool> fileExists)
    {
        var exts = (string.IsNullOrWhiteSpace(pathExt) ? DefaultPathExt : pathExt)
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        var hasDirectory = name.IndexOfAny(new[] { '\\', '/', ':' }) >= 0;
        var dirs = hasDirectory
            ? new List<string> { string.Empty }
            : (pathVariable ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(d => d.Trim('"')).ToList();

        var nameExt = ExtensionOf(name);
        var nameIsRunnable = nameExt.Length > 0 && exts.Contains(nameExt, StringComparer.OrdinalIgnoreCase);
        foreach (var dir in dirs)
        {
            var baseName = dir.Length == 0 ? name : dir.TrimEnd('\\', '/') + "\\" + name;
            // A file without a runnable extension (npm also installs an extensionless shell script) is not startable on Windows.
            if (nameIsRunnable && fileExists(baseName))
            {
                return baseName;
            }
            foreach (var e in exts)
            {
                if (fileExists(baseName + e))
                {
                    return baseName + e;
                }
            }
        }
        return null;
    }

    private static string ExtensionOf(string path)
    {
        var slash = path.LastIndexOfAny(new[] { '\\', '/' });
        var dot = path.LastIndexOf('.');
        return dot > slash + 1 ? path.Substring(dot) : string.Empty;
    }

    private static bool TryQuote(string text, StringBuilder into)
    {
        if (text.IndexOfAny(new[] { '"', '%', '\r', '\n', '\0' }) >= 0)
        {
            return false;
        }
        var trailing = 0;
        for (var i = text.Length - 1; i >= 0 && text[i] == '\\'; i--)
        {
            trailing++;
        }
        into.Append('"').Append(text).Append('\\', trailing).Append('"');
        return true;
    }
}
