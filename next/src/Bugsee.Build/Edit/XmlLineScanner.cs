using System;
using System.Collections.Generic;

namespace Bugsee.Build.Edit;

internal enum LineStart
{
    /// <summary>The line begins in ordinary content: not inside a comment, CDATA, processing instruction, declaration, tag or attribute value.</summary>
    Text,
    Comment,
    CData,
    ProcessingInstruction,
    Declaration,
    InsideTag,
}

internal sealed record XmlLine(int Number, string Text, string Terminator, LineStart Start, int DepthAtStart);

internal enum ElementEventKind
{
    Open,
    SelfClose,
    Close,
}

/// <summary>One element tag. <see cref="Depth"/> is the nesting level of the element (the root is 0). <see cref="Line"/> is where its '&lt;' sits.</summary>
internal sealed record ElementEvent(ElementEventKind Kind, string Name, int Depth, int Line, bool TagStartedInText);

/// <summary>
/// The ONE lexer shared by every transform (workbook 17.2): it knows comments, CDATA, processing instructions,
/// declarations, quoted attribute values, BOM-less text and the three line terminators (CRLF, LF, lone CR), and it
/// records for every line what state the line STARTS in, so an anchor that begins inside a comment is never mistaken
/// for a real one. A file it cannot lex cleanly (mismatched tags, EOF inside a comment, a DTD subset) is
/// <see cref="Malformed"/> and every transform refuses it.
/// </summary>
internal sealed class XmlLineScanner
{
    public List<XmlLine> Lines { get; } = new();
    public List<ElementEvent> Events { get; } = new();
    public bool Malformed { get; private set; }

    public static XmlLineScanner Scan(string text)
    {
        var s = new XmlLineScanner();
        s.Run(text);
        return s;
    }

    private void Run(string text)
    {
        var lineStarts = new List<int> { 0 };
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\r')
            {
                if (i + 1 < text.Length && text[i + 1] == '\n') i++;
                lineStarts.Add(i + 1);
            }
            else if (text[i] == '\n')
            {
                lineStarts.Add(i + 1);
            }
        }
        if (lineStarts[^1] == text.Length && text.Length > 0)
        {
            lineStarts.RemoveAt(lineStarts.Count - 1); // the text ends with a terminator: no empty last line
        }
        if (text.Length == 0)
        {
            return;
        }

        var stack = new Stack<string>();
        var state = LineStart.Text;
        var quote = '\0';
        var tagName = string.Empty;
        var tagClosing = false;
        var tagStartedInText = false;
        var tagLine = 0;
        var tagDepth = 0;
        var pos = 0;

        // Precompute line texts.
        for (var l = 0; l < lineStarts.Count; l++)
        {
            var start = lineStarts[l];
            var end = l + 1 < lineStarts.Count ? lineStarts[l + 1] : text.Length;
            var term = 0;
            if (end > start && text[end - 1] == '\n') term = end - 2 >= start && text[end - 2] == '\r' ? 2 : 1;
            else if (end > start && text[end - 1] == '\r') term = 1;
            Lines.Add(new XmlLine(l + 1, text.Substring(start, end - start - term), text.Substring(end - term, term), LineStart.Text, 0));
        }

        var lineIndex = 0;
        void MarkLines(int upTo)
        {
            // Record, for every line whose first char is at or before upTo, the state at its first char.
            while (lineIndex < lineStarts.Count && lineStarts[lineIndex] <= upTo)
            {
                if (lineStarts[lineIndex] == pos)
                {
                    Lines[lineIndex] = Lines[lineIndex] with { Start = state, DepthAtStart = stack.Count };
                    lineIndex++;
                }
                else
                {
                    break;
                }
            }
        }

        while (pos <= text.Length)
        {
            MarkLines(pos);
            if (pos == text.Length)
            {
                break;
            }
            var c = text[pos];
            switch (state)
            {
                case LineStart.Text:
                    if (c == '<')
                    {
                        if (Match(text, pos, "<!--")) { state = LineStart.Comment; pos += 4; continue; }
                        if (Match(text, pos, "<![CDATA[")) { state = LineStart.CData; pos += 9; continue; }
                        if (Match(text, pos, "<?")) { state = LineStart.ProcessingInstruction; pos += 2; continue; }
                        if (Match(text, pos, "<!")) { state = LineStart.Declaration; pos += 2; continue; }
                        tagClosing = pos + 1 < text.Length && text[pos + 1] == '/';
                        var nameStart = pos + (tagClosing ? 2 : 1);
                        var nameEnd = nameStart;
                        while (nameEnd < text.Length && !char.IsWhiteSpace(text[nameEnd]) && text[nameEnd] != '>' && text[nameEnd] != '/')
                        {
                            nameEnd++;
                        }
                        if (nameEnd == nameStart)
                        {
                            Malformed = true;
                            return;
                        }
                        tagName = text.Substring(nameStart, nameEnd - nameStart);
                        tagStartedInText = true;
                        tagLine = lineIndex == 0 ? 1 : lineIndex; // 1-based line holding '<'
                        tagDepth = tagClosing ? stack.Count - 1 : stack.Count;
                        state = LineStart.InsideTag;
                        pos = nameEnd;
                        continue;
                    }
                    pos++;
                    continue;
                case LineStart.Comment:
                    if (Match(text, pos, "-->")) { state = LineStart.Text; pos += 3; continue; }
                    pos++;
                    continue;
                case LineStart.CData:
                    if (Match(text, pos, "]]>")) { state = LineStart.Text; pos += 3; continue; }
                    pos++;
                    continue;
                case LineStart.ProcessingInstruction:
                    if (Match(text, pos, "?>")) { state = LineStart.Text; pos += 2; continue; }
                    pos++;
                    continue;
                case LineStart.Declaration:
                    if (c == '[') { Malformed = true; return; } // a DTD internal subset: refuse rather than guess
                    if (c == '>') { state = LineStart.Text; }
                    pos++;
                    continue;
                case LineStart.InsideTag:
                    if (quote != '\0')
                    {
                        if (c == quote) quote = '\0';
                        pos++;
                        continue;
                    }
                    if (c == '"' || c == '\'') { quote = c; pos++; continue; }
                    if (c == '>')
                    {
                        var selfClose = pos > 0 && text[pos - 1] == '/' && !tagClosing;
                        if (tagClosing)
                        {
                            if (stack.Count == 0 || stack.Peek() != tagName) { Malformed = true; return; }
                            stack.Pop();
                            Events.Add(new ElementEvent(ElementEventKind.Close, tagName, tagDepth, tagLine, tagStartedInText));
                        }
                        else if (selfClose)
                        {
                            Events.Add(new ElementEvent(ElementEventKind.SelfClose, tagName, tagDepth, tagLine, tagStartedInText));
                        }
                        else
                        {
                            stack.Push(tagName);
                            Events.Add(new ElementEvent(ElementEventKind.Open, tagName, tagDepth, tagLine, tagStartedInText));
                        }
                        state = LineStart.Text;
                    }
                    pos++;
                    continue;
            }
        }

        if (state != LineStart.Text || stack.Count != 0)
        {
            Malformed = true;
        }
    }

    private static bool Match(string text, int pos, string what) =>
        string.CompareOrdinal(text, pos, what, 0, what.Length) == 0;
}
