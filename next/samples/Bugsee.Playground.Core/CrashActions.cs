namespace Bugsee.Playground.Core;

/// <summary>The destructive Errors-tab triggers.</summary>
public enum CrashKind
{
    Managed,
    NativeSegv,
    NativeAbrt,
    BackgroundThread,
    Hang,
}

/// <summary>Descriptors (label, exact call, truthful Expect line) for the crash and hang buttons.</summary>
public static class CrashActions
{
    private const string Reopen = "reopen the app to send the report";

    public static IReadOnlyList<CrashKind> All { get; } = Enum.GetValues<CrashKind>();

    public static ActionDescriptor For(CrashKind kind) => kind switch
    {
        CrashKind.Managed => new ActionDescriptor("errors.crash.managed", "Unhandled managed crash",
            "Dispatcher.Dispatch(() => throw new InvalidOperationException(\"pg-managed-crash\"))",
            "The app dies; a Crash report with the managed stack is sent at the next launch: " + Reopen + ".", destructive: true),
        CrashKind.NativeSegv => new ActionDescriptor("errors.crash.segv", "Native crash: SEGV",
            "NativeCrash.Raise(\"segv\")",
            "The app dies with SIGSEGV. SEGV is not in the default crash mask (a .NET runtime handles it itself), so a report only appears when " +
            "CrashSignals includes Segv (Setup > advanced); otherwise the runtime or OS handles it. Then " + Reopen + ".", destructive: true),
        CrashKind.NativeAbrt => new ActionDescriptor("errors.crash.abrt", "Native crash: ABRT",
            "NativeCrash.Raise(\"abrt\")",
            "The app aborts with SIGABRT, which is in the default crash mask; a Crash report is sent at the next launch: " + Reopen + ".", destructive: true),
        CrashKind.BackgroundThread => new ActionDescriptor("errors.crash.background", "Crash on a background thread",
            "new Thread(() => throw new InvalidOperationException(\"pg-bg-crash\")).Start()",
            "The app dies from a non-UI thread; a Crash report with that thread's managed stack is sent at the next launch: " + Reopen + ".", destructive: true),
        CrashKind.Hang => new ActionDescriptor("errors.hang", "Hang the main thread (6 seconds)",
            "Thread.Sleep(6000) on the UI thread",
            "The UI freezes for 6 seconds. With DetectHang on, a Hang report is sent after the thread resumes; Android may show an ANR dialog.", destructive: true),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>Every trigger runs on both platforms; the NDK-style (shared library) crash is not built, see the Playground notes.</summary>
    public static bool IsSupported(CrashKind kind, PlaygroundPlatform platform) => true;
}
