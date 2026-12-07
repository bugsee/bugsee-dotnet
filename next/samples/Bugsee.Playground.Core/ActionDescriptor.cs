namespace Bugsee.Playground.Core;

/// <summary>What one Playground button is: a label, the exact call it makes, and what should appear in the report.</summary>
public sealed class ActionDescriptor
{
    private const string ExpectPrefix = "Expect:";

    /// <param name="id">A stable id without whitespace, such as <c>data.attr.set</c>; the API coverage table points at it.</param>
    /// <param name="label">The button text.</param>
    /// <param name="callText">The exact call, shown in monospace.</param>
    /// <param name="expect">What should appear in the report or on the dashboard (without the "Expect:" prefix).</param>
    /// <param name="destructive">True for crashes, hangs and data deletion: the UI asks before running it.</param>
    /// <param name="knownIssueId">An id from <see cref="KnownIssues"/> when the call is known to misbehave on a platform.</param>
    public ActionDescriptor(string id, string label, string callText, string expect, bool destructive = false, string? knownIssueId = null)
    {
        Id = Required(id, nameof(id));
        if (Id.Any(char.IsWhiteSpace))
        {
            throw new ArgumentException("An action id has no whitespace.", nameof(id));
        }
        Label = Required(label, nameof(label));
        CallText = Required(callText, nameof(callText));
        Expect = Required(expect, nameof(expect));
        if (Expect.StartsWith(ExpectPrefix, StringComparison.Ordinal))
        {
            throw new ArgumentException("Give the expectation without the \"Expect:\" prefix; the UI adds it.", nameof(expect));
        }
        Destructive = destructive;
        if (knownIssueId != null)
        {
            if (!KnownIssues.TryGet(knownIssueId, out var issue))
            {
                throw new ArgumentException($"Unknown known issue '{knownIssueId}'.", nameof(knownIssueId));
            }
            KnownIssue = issue;
        }
    }

    public string Id { get; }
    public string Label { get; }
    public string CallText { get; }
    public string Expect { get; }
    public bool Destructive { get; }
    public KnownIssue? KnownIssue { get; }
    public string ExpectLine => $"{ExpectPrefix} {Expect}";
    public bool NeedsConfirm => Destructive;

    private static string Required(string value, string name) =>
        string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("Must not be blank.", name) : value.Trim();
}
