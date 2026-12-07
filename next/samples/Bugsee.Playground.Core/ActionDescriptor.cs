namespace Bugsee.Playground.Core;

/// <summary>What one Playground button is: a label, the exact call it makes, and what should appear in the report.</summary>
public sealed class ActionDescriptor
{
    public ActionDescriptor(string id, string label, string callText, string expect, bool destructive = false, string? knownIssueId = null)
    {
        throw new NotImplementedException();
    }

    public string Id { get; }
    public string Label { get; }
    public string CallText { get; }
    public string Expect { get; }
    public bool Destructive { get; }
    public KnownIssue? KnownIssue { get; }
    public string ExpectLine => throw new NotImplementedException();
    public bool NeedsConfirm => throw new NotImplementedException();
}
