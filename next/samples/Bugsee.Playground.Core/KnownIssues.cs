namespace Bugsee.Playground.Core;

public enum KnownIssuePlatform
{
    Any,
    Ios,
    Android,
}

public sealed record KnownIssue(string Id, string Title, string Url, KnownIssuePlatform Platform);

/// <summary>Native SDK issues that make a Playground action misbehave. One file, updated with every SDK pin bump; an entry goes when a fixed SDK is pinned.</summary>
public static class KnownIssues
{
    private static readonly KnownIssue[] Entries =
    {
        new("cocoa-196", "capture.video=false still records", "https://github.com/bugsee/bugsee-cocoa/issues/196", KnownIssuePlatform.Ios),
        new("cocoa-195", "deleteCollectedDataOnDevice only empties the legacy folder; capture data stays", "https://github.com/bugsee/bugsee-cocoa/issues/195", KnownIssuePlatform.Ios),
        new("android-250", "DeleteCollectedDataOnDevice(false) also deletes the rolling capture", "https://github.com/bugsee/bugsee-android/issues/250", KnownIssuePlatform.Android),
        new("cocoa-220", "Report-handler edits on a crash recovered at the next launch are lost", "https://github.com/bugsee/bugsee-cocoa/issues/220", KnownIssuePlatform.Ios),
        new("cocoa-224", "A second CreateReport wipes the first", "https://github.com/bugsee/bugsee-cocoa/issues/224", KnownIssuePlatform.Ios),
        new("cocoa-226", "includeVideo is ignored on a handled exception", "https://github.com/bugsee/bugsee-cocoa/issues/226", KnownIssuePlatform.Ios),
        new("android-247", "LogException labels and includeVideo are ignored", "https://github.com/bugsee/bugsee-android/issues/247", KnownIssuePlatform.Android),
        new("android-248", "Blackout before launch is a no-op", "https://github.com/bugsee/bugsee-android/issues/248", KnownIssuePlatform.Android),
        new("cocoa-223", "An Upload trigger shows as unknown", "https://github.com/bugsee/bugsee-cocoa/issues/223", KnownIssuePlatform.Ios),
        new("android-245", "The feedback greeting is not shown", "https://github.com/bugsee/bugsee-android/issues/245", KnownIssuePlatform.Android),
    };

    public static IReadOnlyList<KnownIssue> All => Entries;

    public static bool TryGet(string id, out KnownIssue? issue)
    {
        issue = Entries.FirstOrDefault(i => i.Id == id);
        return issue != null;
    }

    public static KnownIssue Get(string id) =>
        TryGet(id, out var issue) ? issue! : throw new KeyNotFoundException($"Unknown known issue '{id}'.");

    public static IReadOnlyList<KnownIssue> ForPlatform(PlaygroundPlatform platform)
    {
        var own = platform == PlaygroundPlatform.Ios ? KnownIssuePlatform.Ios : KnownIssuePlatform.Android;
        return Entries.Where(i => i.Platform == KnownIssuePlatform.Any || i.Platform == own).ToArray();
    }
}
