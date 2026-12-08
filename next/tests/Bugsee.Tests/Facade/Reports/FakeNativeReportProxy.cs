using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Reports;

namespace BugseePlugin.Tests.Facade.Reports;

/// <summary>Recording fake of <see cref="INativeReportProxy"/>.</summary>
internal sealed class FakeNativeReportProxy : INativeReportProxy
{
    public string Id { get; set; } = "report-1";

    public BugseeIssueType Type { get; set; } = BugseeIssueType.Bug;

    public int NativeSeverity { get; set; }

    public string? Summary { get; set; }

    public string? Description { get; set; }

    public string? UserIdentifier { get; set; }

    public List<string> LabelState { get; } = new();

    public IReadOnlyList<string> Labels => LabelState;

    public IReadOnlyDictionary<string, object> Attributes { get; set; } = new Dictionary<string, object> { ["k"] = "v" };

    public int AttachmentCount { get; set; }

    public bool ThrowOnCall { get; set; }

    public bool RefuseAttachments { get; set; }

    public List<IReadOnlyList<string>> LabelReplacements { get; } = new();

    public List<string> Attached { get; } = new();

    /// <summary>Every file add as it crossed: the path, the move flag, and the file's bytes at the time of the call (null if absent).</summary>
    public List<(string Path, bool Move, byte[]? Content)> FileCalls { get; } = new();

    public int Clears { get; private set; }

    public void ReplaceLabels(IReadOnlyList<string> labels)
    {
        Throw();
        LabelReplacements.Add(labels);
        LabelState.Clear();
        LabelState.AddRange(labels);
    }

    public bool AddAttachmentFile(string path, string name, string? mimeType, bool move)
    {
        FileCalls.Add((path, move, System.IO.File.Exists(path) ? System.IO.File.ReadAllBytes(path) : null));
        Throw();
        if (RefuseAttachments) return false;
        Attached.Add("file:" + name);
        return true;
    }

    public bool AddAttachmentBytes(byte[] data, string name, string? mimeType)
    {
        Throw();
        if (RefuseAttachments) return false;
        Attached.Add("bytes:" + name);
        return true;
    }

    public void ClearAttachments()
    {
        Throw();
        Clears++;
        Attached.Clear();
    }

    private void Throw()
    {
        if (ThrowOnCall) throw new InvalidOperationException("native says SECRET-VALUE-123");
    }
}
