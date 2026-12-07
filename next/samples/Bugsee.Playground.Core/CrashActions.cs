namespace Bugsee.Playground.Core;

/// <summary>The destructive Errors-tab triggers.</summary>
public enum CrashKind
{
    Managed,
    NativeSegv,
    NativeAbrt,
    BackgroundThread,
    AndroidNdk,
    Hang,
}

/// <summary>Descriptors (label, exact call, truthful Expect line) for the crash and hang buttons.</summary>
public static class CrashActions
{
    public static IReadOnlyList<CrashKind> All { get; } = Array.Empty<CrashKind>();

    public static ActionDescriptor For(CrashKind kind) => throw new NotImplementedException();

    public static bool IsSupported(CrashKind kind, PlaygroundPlatform platform) => throw new NotImplementedException();
}
