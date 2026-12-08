using BugseePlayground.Session;
using Bugsee.Playground.Core;
using BugseePlugin;
using BugseePlayground.Errors;
using BugseePlayground.Ui;

namespace BugseePlayground;

// The app namespace is outside "Bugsee", but Bugsee.Playground.Core puts a namespace called Bugsee in scope; this alias (inside the namespace) wins over it.
using Bugsee = BugseePlugin.Bugsee;

public partial class ErrorsPage : ContentPage
{
    private static readonly ActionDescriptor LogException = ErrorsActions.Get("errors.log-exception");

    private static readonly ActionDescriptor LogExceptionInner = ErrorsActions.Get("errors.log-exception.inner");

    private static readonly ActionDescriptor LogUnhandled = ErrorsActions.Get("errors.log-unhandled");

    private static readonly ActionDescriptor Assert = ErrorsActions.Get("errors.assert");

    private static readonly ActionDescriptor AssertTrue = ErrorsActions.Get("errors.assert.true");

    private static readonly ActionDescriptor CaughtNull = ErrorsActions.Get("errors.caught-null");

    private static readonly ActionDescriptor Notify = ErrorsActions.Get("errors.notify");

    private static readonly ActionDescriptor Install = ErrorsActions.Get("errors.handlers.install");

    private static readonly ActionDescriptor Uninstall = ErrorsActions.Get("errors.handlers.uninstall");

    private static readonly ActionDescriptor TaskExceptions = ErrorsActions.Get("errors.handlers.task-exceptions");

    private static readonly ActionDescriptor Unobserved = ErrorsActions.Get("errors.unobserved-task");

    public ErrorsPage()
    {
        InitializeComponent();
        var log = Result.Log;
        ReportHandlers.UseLog(log.Add);

        HandledSection.Add(new ActionButton(LogException, log).ReturnsAsync(async () =>
        {
            try { throw new InvalidOperationException("pg-handled"); }
            catch (Exception ex)
            {
                ReportHandlers.Install();
                return await ReportHandlers.Tagger.LogAsync(ErrorsActions.HandledTag, () => Bugsee.LogException(ex, "Pg.Handled"));
            }
        }));
        HandledSection.Add(new ActionButton(LogExceptionInner, log).ReturnsAsync(() =>
        {
            ReportHandlers.Install();
            return ReportHandlers.Tagger.LogAsync(ErrorsActions.InnerTag, () =>
                Bugsee.LogException(new InvalidOperationException("pg-outer", new IOException("pg-inner"))));
        }));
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
