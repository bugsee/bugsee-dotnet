using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Bugsee.Build.Safety;

namespace Bugsee.Build.Edit;

internal enum EditAction
{
    Apply,
    Remove,
}

internal sealed record FileEditOutcome(EditStatus Status, bool Written, string Note, string[] AddedLines, string[] RemovedLines);

/// <summary>
/// Reads, transforms and (unless dry-run) safely replaces ONE project file the user named. Safety rules:
///  - only .csproj/.props/.targets, never a symlink, never read-only, UTF-8 only (a BOM is preserved);
///  - the new bytes are written to a temp file beside the original and swapped in only if the original is still
///    byte-for-byte what was read, re-checked just before the rename (an edit saved meanwhile is detected; one landing
///    between that check and the rename cannot be, as no platform offers a conditional rename), keeping the Unix mode;
///  - nothing is written when the result equals the input (idempotence), and a dry run never writes;
///  - a token can never be written: the recipe has no free-text field, and as a second check the output is refused if
///    it contains the credential the caller holds (workbook 17, and the rule that a token never lands in a tracked file).
/// </summary>
internal static class ProjectFileEditor
{
    private static readonly string[] AllowedExtensions = { ".csproj", ".props", ".targets" };
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static FileEditOutcome Run(string path, EditAction action, SymbolsOptions? options, bool dryRun, Secret guardSecret, Action? beforeSwap = null, Action<string>? afterStage = null)
    {
        var name = Path.GetFileName(path);
        var ext = Path.GetExtension(path);
        if (Array.FindIndex(AllowedExtensions, a => a.Equals(ext, StringComparison.OrdinalIgnoreCase)) < 0)
        {
            return Refused("'" + name + "' is not a .csproj, .props or .targets file; only those are edited.");
        }
        var info = new FileInfo(path);
        if (!info.Exists)
        {
            return Refused("'" + name + "' does not exist; the tool never creates a project file.");
        }
        if (info.LinkTarget != null)
        {
            return Refused("'" + name + "' is a symbolic link; edit the real file instead.");
        }
        if (info.IsReadOnly)
        {
            return Refused("'" + name + "' is read-only; it was not touched.");
        }

        byte[] original;
        try
        {
            original = File.ReadAllBytes(path);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            return Refused(SafeText.Describe("Reading '" + name + "'", e));
        }

        var hasBom = original.Length >= 3 && original[0] == 0xEF && original[1] == 0xBB && original[2] == 0xBF;
        if (original.Length >= 2 && ((original[0] == 0xFF && original[1] == 0xFE) || (original[0] == 0xFE && original[1] == 0xFF)))
        {
            return Refused("'" + name + "' is UTF-16; only UTF-8 project files are edited.");
        }
        string text;
        try
        {
            text = StrictUtf8.GetString(original, hasBom ? 3 : 0, original.Length - (hasBom ? 3 : 0));
        }
        catch (DecoderFallbackException)
        {
            return Refused("'" + name + "' is not valid UTF-8; it was not touched.");
        }
        if (text.Contains('\0'))
        {
            return Refused("'" + name + "' contains NUL characters; it was not touched.");
        }

        var result = action == EditAction.Apply
            ? SymbolsRecipe.Apply(text, options ?? new SymbolsOptions(true, null))
            : SymbolsRecipe.Remove(text);
        var note = "'" + name + "': " + result.Note;
        if (result.Status == EditStatus.Refused)
        {
            return new FileEditOutcome(EditStatus.Refused, false, note, Array.Empty<string>(), Array.Empty<string>());
        }
        var (added, removed) = Diff(text, result.Text);
        if (added.Any(l => guardSecret.AppearsIn(l)))
        {
            return Refused("The edit would write the credential into '" + name + "'; refused.");
        }
        if (result.Status == EditStatus.Unchanged || string.Equals(result.Text, text, StringComparison.Ordinal))
        {
            return new FileEditOutcome(EditStatus.Unchanged, false, note, Array.Empty<string>(), Array.Empty<string>());
        }
        if (dryRun)
        {
            return new FileEditOutcome(result.Status, false, note + " (dry run: not written)", added, removed);
        }

        var newBytes = Encode(result.Text, hasBom);
        var failure = SafeReplace(path, original, newBytes, beforeSwap, afterStage);
        if (failure != null)
        {
            return Refused("'" + name + "': " + failure);
        }
        return new FileEditOutcome(result.Status, true, note, added, removed);
    }

    internal static byte[] Encode(string text, bool bom)
    {
        var body = StrictUtf8.GetBytes(text);
        if (!bom)
        {
            return body;
        }
        var all = new byte[body.Length + 3];
        all[0] = 0xEF; all[1] = 0xBB; all[2] = 0xBF;
        Buffer.BlockCopy(body, 0, all, 3, body.Length);
        return all;
    }

    private static string? SafeReplace(string path, byte[] expectedOriginal, byte[] newBytes, Action? beforeSwap, Action<string>? afterStage)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var temp = Path.Combine(dir, ".bugsee-edit-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            // Created new and owner-only: the full project is in this file before the original's mode is applied, so
            // it must not be readable by others meanwhile (a 0600 project would otherwise be staged as 0644).
            var stage = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
            if (!OperatingSystem.IsWindows())
            {
                stage.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }
            using (var staged = new FileStream(temp, stage))
            {
                staged.Write(newBytes, 0, newBytes.Length);
            }
            afterStage?.Invoke(temp); // test seam: the staged copy, before its final mode is applied
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(temp, File.GetUnixFileMode(path));
            }
            beforeSwap?.Invoke(); // test seam: a concurrent writer
            // Re-check just before the swap: never overwrite a change made since we read the file.
            var now = File.ReadAllBytes(path);
            if (!SHA256.HashData(now).AsSpan().SequenceEqual(SHA256.HashData(expectedOriginal)))
            {
                return "the file changed while it was being edited; nothing was written. Run again.";
            }
            File.Move(temp, path, overwrite: true);
            return null;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            return SafeText.Describe("Writing the file", e);
        }
        finally
        {
            try
            {
                if (File.Exists(temp))
                {
                    File.Delete(temp);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
            }
        }
    }

    private static (string[] Added, string[] Removed) Diff(string before, string after)
    {
        var a = XmlLineScanner.Scan(before).Lines;
        var b = XmlLineScanner.Scan(after).Lines;
        // The report is about content: a surviving line whose terminator changed only because a removed line between
        // its CR and an LF let them join is not an edit of that line (the bytes written are unaffected by this).
        bool Same(XmlLine x, XmlLine y) => x.Text == y.Text;
        var i = 0;
        while (i < a.Count && i < b.Count && Same(a[i], b[i])) i++;
        var ja = a.Count - 1;
        var jb = b.Count - 1;
        while (ja >= i && jb >= i && Same(a[ja], b[jb])) { ja--; jb--; }
        var midA = a.Skip(i).Take(Math.Max(0, ja - i + 1)).ToList();
        var midB = b.Skip(i).Take(Math.Max(0, jb - i + 1)).ToList();
        // The recipe either inserts/rewrites one contiguous run or only deletes lines (stray markers, possibly far
        // apart). For a pure deletion (or insertion) the shorter side survives in order inside the longer one: report
        // just the lines that are not part of it, never the customer's own lines between two deleted ones.
        if (midB.Count > 0 && midA.Count > midB.Count && Unmatched(midA, midB, Same) is { } removedOnly)
        {
            return (Array.Empty<string>(), removedOnly.Select(l => l.Text).ToArray());
        }
        if (midA.Count > 0 && midB.Count > midA.Count && Unmatched(midB, midA, Same) is { } addedOnly)
        {
            return (addedOnly.Select(l => l.Text).ToArray(), Array.Empty<string>());
        }
        return (midB.Select(l => l.Text).ToArray(), midA.Select(l => l.Text).ToArray());
    }

    /// <summary>The lines of <paramref name="longer"/> left over when <paramref name="shorter"/> is matched in order
    /// inside it, or null when it is not a subsequence (a real rewrite).</summary>
    private static List<XmlLine>? Unmatched(List<XmlLine> longer, List<XmlLine> shorter, Func<XmlLine, XmlLine, bool> same)
    {
        var rest = new List<XmlLine>();
        var k = 0;
        foreach (var line in longer)
        {
            if (k < shorter.Count && same(line, shorter[k]))
            {
                k++;
            }
            else
            {
                rest.Add(line);
            }
        }
        return k == shorter.Count ? rest : null;
    }

    private static FileEditOutcome Refused(string note) =>
        new(EditStatus.Refused, false, note, Array.Empty<string>(), Array.Empty<string>());
}
