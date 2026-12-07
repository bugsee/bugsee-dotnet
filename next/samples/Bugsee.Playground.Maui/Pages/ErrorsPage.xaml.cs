using Bugsee.Playground.Core;
using BugseePlugin;
using BugseePlayground.Errors;
using BugseePlayground.Ui;

namespace BugseePlayground;

// The app namespace is outside "Bugsee", but Bugsee.Playground.Core puts a namespace called Bugsee in scope; this alias (inside the namespace) wins over it.
using Bugsee = BugseePlugin.Bugsee;

public partial class ErrorsPage : ContentPage
{
    private static readonly ActionDescriptor LogException = new("errors.log-exception", "Log handled exception",
        "await Bugsee.LogException(ex, \"Pg.Handled\")",
        "A handled-exception report (type Error) with the managed stack of a thrown and caught InvalidOperationException; returns True.");

    private static readonly ActionDescriptor LogExceptionInner = new("errors.log-exception.inner", "Log exception with inner exception",
        "await Bugsee.LogException(new InvalidOperationException(\"pg-outer\", new IOException(\"pg-inner\")))",
        "A handled report whose exception chain shows the outer and the inner exception; returns True. No domain is given.");

    private static readonly ActionDescriptor LogUnhandled = new("errors.log-unhandled", "Log as unhandled",
        "await Bugsee.LogUnhandledException(ex)",
        "A report marked unhandled without ending the app; returns True.");

    private static readonly ActionDescriptor Assert = new("errors.assert", "Assert false",
        "Bugsee.Assert(false, \"pg assert\", \"ErrorsPage.cs\")",
        "A handled report whose reason is the description plus the location.");

    private static readonly ActionDescriptor AssertTrue = new("errors.assert.true", "Assert true (control)",
        "Bugsee.Assert(true, \"never reported\")", "Nothing is reported.");

    private static readonly ActionDescriptor CaughtNull = new("errors.caught-null", "Caught null reference (control)",
        "string? s = null; try { _ = s!.Length; } catch (NullReferenceException) { }",
        "No report and the app survives: a caught exception is not an error to Bugsee.");

    private static readonly ActionDescriptor Notify = new("errors.notify", "Notify the dashboard",
        "Bugsee.Notify(\"Playground notice\", \"from the Errors tab\", BugseeSeverityLevel.Low)",
        "-> True. A notification (no bundle) reaches the dashboard.");

    private static readonly ActionDescriptor Install = new("errors.handlers.install", "Install handlers",
        "Bugsee.InstallExceptionHandlers(BugseeExceptionHandlers.All)",
        "Later unhandled managed exceptions (AppDomain, unobserved task, platform) are reported.");

    private static readonly ActionDescriptor Uninstall = new("errors.handlers.uninstall", "Uninstall handlers",
        "Bugsee.UninstallExceptionHandlers()",
        "Later unhandled managed exceptions are no longer reported by the managed hooks.");

    private static readonly ActionDescriptor TaskExceptions = new("errors.handlers.task-exceptions", "Read HandleTaskExceptions",
        "Bugsee.HandleTaskExceptions",
        "-> the current value; the switch above changes it.");

    private static readonly ActionDescriptor Unobserved = new("errors.unobserved-task", "Unobserved task exception",
        "Task.Run(() => throw new InvalidOperationException(\"pg-unobserved\")); GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();",
        "With HandleTaskExceptions on (and the handler installed) a report appears after the collection; with it off, none. The app survives either way.");

    public ErrorsPage()
    {
        InitializeComponent();
        var log = Result.Log;

        HandledSection.Add(new ActionButton(LogException, log).ReturnsAsync(async () =>
        {
            try { throw new InvalidOperationException("pg-handled"); }
            catch (Exception ex) { return await Bugsee.LogException(ex, "Pg.Handled"); }
        }));
        HandledSection.Add(new ActionButton(LogExceptionInner, log).ReturnsAsync(() =>
            Bugsee.LogException(new InvalidOperationException("pg-outer", new IOException("pg-inner")))));
        HandledSection.Add(new ActionButton(LogUnhandled, log).ReturnsAsync(() =>
            Bugsee.LogUnhandledException(new InvalidOperationException("pg-logged-unhandled"))));
        HandledSection.Add(new ActionButton(Assert, log).Does(() => Bugsee.Assert(false, "pg assert", "ErrorsPage.cs")));
        HandledSection.Add(new ActionButton(AssertTrue, log).Does(() => Bugsee.Assert(true, "never reported")));
        HandledSection.Add(new ActionButton(CaughtNull, log).Does(() =>
        {
            string? s = null;
            try { _ = s!.Length; }
            catch (NullReferenceException) { }
        }));
        HandledSection.Add(new ActionButton(Notify, log).Returns(() =>
            Bugsee.Notify("Playground notice", "from the Errors tab", BugseeSeverityLevel.Low)));

        var taskSwitch = new ToggleRow { Text = "HandleTaskExceptions", Detail = "Bugsee.HandleTaskExceptions = value", IsToggled = Bugsee.HandleTaskExceptions };
        taskSwitch.Toggled += (_, _) => log.Run(() => { Bugsee.HandleTaskExceptions = taskSwitch.IsToggled; });
        HandlersSection.Add(taskSwitch);
        HandlersSection.Add(new ActionButton(TaskExceptions, log).Returns(() => Bugsee.HandleTaskExceptions));
        HandlersSection.Add(new ActionButton(Install, log).Does(() => Bugsee.InstallExceptionHandlers(BugseeExceptionHandlers.All)));
        HandlersSection.Add(new ActionButton(Uninstall, log).Does(() => Bugsee.UninstallExceptionHandlers()));
        HandlersSection.Add(new ActionButton(Unobserved, log).Does(() =>
        {
            Task.Run(() => throw new InvalidOperationException("pg-unobserved"));
            Thread.Sleep(300);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }));

        CrashSection.Add(new ActionButton(CrashActions.For(CrashKind.Managed), log)
            .Does(() => Dispatcher.Dispatch(() => throw new InvalidOperationException("pg-managed-crash"))));
        CrashSection.Add(new ActionButton(CrashActions.For(CrashKind.BackgroundThread), log).Does(NativeCrash.CrashOnBackgroundThread));
        CrashSection.Add(new ActionButton(CrashActions.For(CrashKind.NativeSegv), log).Does(() => NativeCrash.Raise("segv")));
        CrashSection.Add(new ActionButton(CrashActions.For(CrashKind.NativeAbrt), log).Does(() => NativeCrash.Raise("abrt")));
        CrashSection.Add(new ActionButton(CrashActions.For(CrashKind.Hang), log).Does(() => NativeCrash.Hang(TimeSpan.FromSeconds(6))));
    }
}
