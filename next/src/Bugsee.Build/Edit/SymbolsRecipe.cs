using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Bugsee.Build.Edit;

/// <summary>What the "symbols" block carries. Every value is validated against a closed vocabulary: there is no free-text
/// field, so nothing (a token included) can be written into a customer's file through this recipe.</summary>
internal sealed record SymbolsOptions(bool UploadSymbols, string? Kinds)
{
    public static readonly string[] AllowedKinds = { "pdb", "dsym", "mapping", "native" };

    public string? Validate()
    {
        if (Kinds == null)
        {
            return null;
        }
        var parts = Kinds.Split(';');
        if (parts.Length == 0 || parts.Any(p => !AllowedKinds.Contains(p, StringComparer.Ordinal)) || parts.Distinct(StringComparer.Ordinal).Count() != parts.Length)
        {
            return "Kinds must be a ';'-separated list of: " + string.Join(", ", AllowedKinds) + ".";
        }
        return null;
    }
}

internal enum EditStatus
{
    Applied,
    Updated,
    Unchanged,
    Removed,
    /// <summary>Refused: the file was not touched. <see cref="EditResult.Message"/> says why and what to do by hand.</summary>
    Refused,
}

/// <summary>
/// The outcome of a transform on text. <see cref="Text"/> is the new content when the status changed it.
/// <see cref="Note"/> is a safe, fixed-vocabulary message (never a value from the file: workbook 17.7, 1.6).
/// </summary>
internal sealed record EditResult(EditStatus Status, string Text, string Note);

/// <summary>
/// The project-file recipe: one marked block, inserted before the closing &lt;/Project&gt; line, holding the Bugsee
/// symbol-upload properties. The rules (workbook Part 17):
///  - the anchor is a whole line that is exactly the root closer, at depth zero, found exactly once, starting in
///    ordinary text (17.1-17.3); anything else is refused;
///  - our block is recognised only by its marker lines AND an exact body match (17.4); a body that was edited, or a
///    stray marker, is refused (apply) or loses only its own marker comment lines (remove);
///  - a property the customer declared themselves is never duplicated and never removed (17.5);
///  - idempotent, reversible byte for byte, and a stale block of ours is rewritten in place (17.6).
/// </summary>
internal static class SymbolsRecipe
{
    public const string Begin = "<!-- bugsee:begin symbols v1 -->";
    public const string End = "<!-- bugsee:end symbols -->";
    public const string Root = "Project";
    private const string PropUpload = "BugseeUploadSymbols";
    private const string PropKinds = "BugseeSymbolKinds";

    private static readonly Regex UploadLine = new(@"^<BugseeUploadSymbols>(true|false)</BugseeUploadSymbols>$", RegexOptions.CultureInvariant);
    private static readonly Regex KindsLine = new(@"^<BugseeSymbolKinds>([a-z;]+)</BugseeSymbolKinds>$", RegexOptions.CultureInvariant);

    internal static IReadOnlyList<string> Render(SymbolsOptions options, string indent, string unit)
    {
        var lines = new List<string>
        {
            indent + Begin,
            indent + "<PropertyGroup>",
            indent + unit + "<" + PropUpload + ">" + (options.UploadSymbols ? "true" : "false") + "</" + PropUpload + ">",
        };
        if (options.Kinds != null)
        {
            lines.Add(indent + unit + "<" + PropKinds + ">" + options.Kinds + "</" + PropKinds + ">");
        }
        lines.Add(indent + "</PropertyGroup>");
        lines.Add(indent + End);
        return lines;
    }

    public static EditResult Apply(string text, SymbolsOptions options)
    {
        var bad = options.Validate();
        if (bad != null)
        {
            return Refuse(text, bad);
        }
        var scan = XmlLineScanner.Scan(text);
        if (scan.Malformed || scan.Lines.Count == 0)
        {
            return Refuse(text, "The file could not be read as well-formed XML text. Add the " + PropUpload + " property by hand.");
        }

        var block = FindBlock(scan, out var blockProblem);
        if (blockProblem != null)
        {
            return Refuse(text, blockProblem);
        }

        var anchor = FindAnchor(scan, out var anchorProblem);
        if (anchor == null)
        {
            return Refuse(text, anchorProblem!);
        }

        if (block == null)
        {
            if (CustomerDeclares(scan, null))
            {
                return new EditResult(EditStatus.Unchanged, text, "The project already declares " + PropUpload + " itself; nothing was added.");
            }
            var (indent, unit) = Layout(scan, anchor);
            var nl = NewLineFor(scan, anchor);
            var rendered = string.Concat(Render(options, indent, unit).Select(l => l + nl));
            var offset = LineOffset(scan, anchor.Number - 1);
            return new EditResult(EditStatus.Applied, text.Insert(offset, rendered), "Added the symbols block.");
        }

        // Our block is present: rewrite it in place when the options changed, otherwise leave the file alone.
        var parsed = ParseBlock(scan, block.Value);
        if (parsed == null)
        {
            return Refuse(text, "The Bugsee symbols block was edited by hand, so it is left alone. Restore it or delete the marked block, then run again.");
        }
        if (parsed.Value.Options == options)
        {
            return new EditResult(EditStatus.Unchanged, text, "The symbols block is already current.");
        }
        if (CustomerDeclares(scan, block))
        {
            // 17.5 holds on the update path too: a declaration outside our block is the customer's, and we stop.
            return new EditResult(EditStatus.Unchanged, text, "The project declares " + PropUpload + " or " + PropKinds + " outside the Bugsee block; the block was left as it is.");
        }
        var begin = scan.Lines[block.Value.BeginIndex];
        var replacement = string.Concat(Render(options, parsed.Value.Indent, parsed.Value.Unit).Select(l => l + begin.Terminator));
        var from = LineOffset(scan, block.Value.BeginIndex);
        var to = LineOffset(scan, block.Value.EndIndex + 1);
        return new EditResult(EditStatus.Updated, text.Substring(0, from) + replacement + text.Substring(to), "Rewrote the symbols block in place.");
    }

    public static EditResult Remove(string text)
    {
        var scan = XmlLineScanner.Scan(text);
        if (scan.Malformed || scan.Lines.Count == 0)
        {
            return Refuse(text, "The file could not be read as well-formed XML text. Remove the Bugsee symbols block by hand.");
        }

        var block = FindBlock(scan, out var problem, tolerateStray: true);
        if (problem != null)
        {
            return Refuse(text, problem);
        }
        if (block == null)
        {
            // Only a stray marker comment of ours may go, and only that exact line.
            var stray = scan.Lines.Where(IsMarkerLine).ToList();
            if (stray.Count == 0)
            {
                return new EditResult(EditStatus.Unchanged, text, "No Bugsee symbols block is present.");
            }
            var sb = new StringBuilder(text);
            foreach (var line in stray.OrderByDescending(l => l.Number))
            {
                var at = LineOffset(scan, line.Number - 1);
                sb.Remove(at, line.Text.Length + line.Terminator.Length);
            }
            return new EditResult(EditStatus.Removed, sb.ToString(), "Removed a stray Bugsee marker comment; nothing else was touched.");
        }

        if (ParseBlock(scan, block.Value) == null)
        {
            return Refuse(text, "The Bugsee symbols block was edited by hand, so it is left alone. Delete the marked block by hand.");
        }
        var start = LineOffset(scan, block.Value.BeginIndex);
        var end = LineOffset(scan, block.Value.EndIndex + 1);
        return new EditResult(EditStatus.Removed, text.Remove(start, end - start), "Removed the symbols block.");
    }

    // ------------------------------------------------------------------------------------------------ internals

    private readonly record struct Block(int BeginIndex, int EndIndex);

    private static EditResult Refuse(string text, string note) => new(EditStatus.Refused, text, note);

    private static bool IsMarkerLine(XmlLine l)
    {
        if (l.Start != LineStart.Text)
        {
            return false;
        }
        var t = l.Text.Trim();
        return t == Begin || t == End;
    }

    private static Block? FindBlock(XmlLineScanner scan, out string? problem, bool tolerateStray = false)
    {
        problem = null;
        var begins = new List<int>();
        var ends = new List<int>();
        for (var i = 0; i < scan.Lines.Count; i++)
        {
            var l = scan.Lines[i];
            if (!IsMarkerLine(l))
            {
                continue;
            }
            (l.Text.Trim() == Begin ? begins : ends).Add(i);
        }
        if (begins.Count == 0 && ends.Count == 0)
        {
            return null;
        }
        if (begins.Count == 1 && ends.Count == 1 && begins[0] < ends[0])
        {
            return new Block(begins[0], ends[0]);
        }
        if (tolerateStray)
        {
            return null;
        }
        problem = "The file holds an unbalanced or repeated Bugsee marker comment. Run remove, or delete the marked lines by hand, then run again.";
        return null;
    }

    private static XmlLine? FindAnchor(XmlLineScanner scan, out string? problem)
    {
        problem = null;
        var closers = scan.Events.Where(e => e.Kind == ElementEventKind.Close && e.Depth == 0).ToList();
        var root = scan.Events.FirstOrDefault();
        if (root == null || root.Name != Root || closers.Count != 1 || closers[0].Name != Root)
        {
            problem = "Expected a single root element <" + Root + ">. Add the " + PropUpload + " property to the project by hand.";
            return null;
        }
        var line = scan.Lines[closers[0].Line - 1];
        if (line.Text.Trim() != "</" + Root + ">")
        {
            problem = "The closing </" + Root + "> tag must be alone on its own line (it is not). Add the " + PropUpload + " property by hand.";
            return null;
        }
        if (line.Start != LineStart.Text || !closers[0].TagStartedInText)
        {
            problem = "The closing </" + Root + "> line starts inside a comment or other markup. Add the " + PropUpload + " property by hand.";
            return null;
        }
        return line;
    }

    private static (string Indent, string Unit) Layout(XmlLineScanner scan, XmlLine anchor)
    {
        var indent = LeadingWhitespace(anchor.Text);
        var first = scan.Events.FirstOrDefault(e => e.Kind != ElementEventKind.Close && e.Depth == 1 && e.TagStartedInText);
        var unit = "  ";
        if (first != null)
        {
            var entry = LeadingWhitespace(scan.Lines[first.Line - 1].Text);
            if (entry.Length > indent.Length && entry.StartsWith(indent, StringComparison.Ordinal))
            {
                unit = entry.Substring(indent.Length);
            }
        }
        return (indent + unit, unit);
    }

    private static string NewLineFor(XmlLineScanner scan, XmlLine anchor)
    {
        // The terminator of the line the block will sit next to; fall back to the first one in the file, then LF.
        for (var i = anchor.Number - 2; i >= 0; i--)
        {
            if (scan.Lines[i].Terminator.Length > 0) return scan.Lines[i].Terminator;
        }
        var any = scan.Lines.FirstOrDefault(l => l.Terminator.Length > 0);
        return any?.Terminator ?? "\n";
    }

    private static string LeadingWhitespace(string s)
    {
        var i = 0;
        while (i < s.Length && (s[i] == ' ' || s[i] == '\t')) i++;
        return s.Substring(0, i);
    }

    /// <summary>Character offset of the start of zero-based line <paramref name="index"/> (the text length for one past the end).</summary>
    private static int LineOffset(XmlLineScanner scan, int index)
    {
        var offset = 0;
        for (var i = 0; i < index && i < scan.Lines.Count; i++)
        {
            offset += scan.Lines[i].Text.Length + scan.Lines[i].Terminator.Length;
        }
        return offset;
    }

    private static bool CustomerDeclares(XmlLineScanner scan, Block? ours)
    {
        foreach (var e in scan.Events)
        {
            if (e.Kind == ElementEventKind.Close || !e.TagStartedInText)
            {
                continue;
            }
            if (!(e.Name.Equals(PropUpload, StringComparison.OrdinalIgnoreCase) || e.Name.Equals(PropKinds, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }
            if (ours is { } b && e.Line - 1 > b.BeginIndex && e.Line - 1 < b.EndIndex)
            {
                continue;
            }
            return true;
        }
        return false;
    }

    private static (SymbolsOptions Options, string Indent, string Unit)? ParseBlock(XmlLineScanner scan, Block block)
    {
        var begin = scan.Lines[block.BeginIndex];
        var indent = LeadingWhitespace(begin.Text);
        if (begin.DepthAtStart != 1 || scan.Lines[block.EndIndex].DepthAtStart != 1)
        {
            return null; // a marker nested somewhere else is not ours
        }
        var bodyLines = scan.Lines.Skip(block.BeginIndex + 1).Take(block.EndIndex - block.BeginIndex - 1).ToList();
        if (bodyLines.Count < 3 || bodyLines.Any(l => l.Start != LineStart.Text))
        {
            return null;
        }
        var upload = UploadLine.Match(bodyLines[1].Text.Trim());
        if (!upload.Success)
        {
            return null;
        }
        string? kinds = null;
        if (bodyLines.Count == 4)
        {
            var k = KindsLine.Match(bodyLines[2].Text.Trim());
            if (!k.Success)
            {
                return null;
            }
            kinds = k.Groups[1].Value;
        }
        else if (bodyLines.Count != 3)
        {
            return null;
        }
        var unit = LeadingWhitespace(bodyLines[1].Text);
        if (!unit.StartsWith(indent, StringComparison.Ordinal))
        {
            return null;
        }
        unit = unit.Substring(indent.Length);
        var options = new SymbolsOptions(upload.Groups[1].Value == "true", kinds);
        if (options.Validate() != null)
        {
            return null;
        }
        // The exact oracle: the body must be byte-for-byte what we would render, terminators included.
        var expected = Render(options, indent, unit).Skip(1).Take(bodyLines.Count).ToList();
        for (var i = 0; i < bodyLines.Count; i++)
        {
            if (bodyLines[i].Text != expected[i] || bodyLines[i].Terminator != begin.Terminator)
            {
                return null;
            }
        }
        if (scan.Lines[block.EndIndex].Text != indent + End || scan.Lines[block.EndIndex].Terminator != begin.Terminator)
        {
            return null;
        }
        return (options, indent, unit);
    }
}
