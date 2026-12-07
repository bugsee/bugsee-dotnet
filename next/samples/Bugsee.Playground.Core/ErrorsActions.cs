namespace Bugsee.Playground.Core;

/// <summary>Every non-destructive action of the Errors tab as a descriptor (the crash and hang buttons are in <see cref="CrashActions"/>); the page attaches the calls.</summary>
public static class ErrorsActions
{
    public static IReadOnlyList<ActionDescriptor> All { get; } = new[]
    {
        new ActionDescriptor("errors.log-exception", "Log handled exception",
            "await Bugsee.LogException(ex, \"Pg.Handled\")",
            "A handled-exception report (type Error) with the managed stack of a thrown and caught InvalidOperationException; returns True."),
        new ActionDescriptor("errors.log-exception.inner", "Log exception with inner exception",
            "await Bugsee.LogException(new InvalidOperationException(\"pg-outer\", new IOException(\"pg-inner\")))",
            "A handled report whose exception chain shows the outer and the inner exception; returns True. No domain is given."),
        new ActionDescriptor("errors.log-unhandled", "Log as unhandled",
            "await Bugsee.LogUnhandledException(ex)",
            "A report marked unhandled without ending the app; returns True."),
        new ActionDescriptor("errors.assert", "Assert false",
            "Bugsee.Assert(false, \"pg assert\", \"ErrorsPage.cs\")",
            "A handled report whose reason is the description plus the location."),
        new ActionDescriptor("errors.assert.true", "Assert true (control)",
            "Bugsee.Assert(true, \"never reported\")", "Nothing is reported."),
        new ActionDescriptor("errors.caught-null", "Caught null reference (control)",
            "string? s = null; try { _ = s!.Length; } catch (NullReferenceException) { }",
            "No report and the app survives: a caught exception is not an error to Bugsee."),
        new ActionDescriptor("errors.notify", "Notify the dashboard",
            "Bugsee.Notify(\"Playground notice\", \"from the Errors tab\", BugseeSeverityLevel.Low)",
            "-> True. A notification (no bundle) reaches the dashboard."),
        new ActionDescriptor("errors.handlers.install", "Install handlers",
            "Bugsee.InstallExceptionHandlers(BugseeExceptionHandlers.All)",
            "Later unhandled managed exceptions (AppDomain, unobserved task, platform) are reported."),
        new ActionDescriptor("errors.handlers.uninstall", "Uninstall handlers",
            "Bugsee.UninstallExceptionHandlers()",
            "Later unhandled managed exceptions are no longer reported by the managed hooks."),
        new ActionDescriptor("errors.handlers.task-exceptions", "Read HandleTaskExceptions",
            "Bugsee.HandleTaskExceptions",
            "-> the current value; the switch above changes it."),
        new ActionDescriptor("errors.unobserved-task", "Unobserved task exception",
            "Task.Run(() => throw new InvalidOperationException(\"pg-unobserved\")); GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();",
            "With HandleTaskExceptions on (and the handler installed) a report appears after the collection; with it off, none. The app survives either way."),
    };

    public static ActionDescriptor Get(string id) => All.Single(a => a.Id == id);
}
