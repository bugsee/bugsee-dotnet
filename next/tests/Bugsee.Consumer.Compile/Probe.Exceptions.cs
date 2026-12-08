// Old-style customer code for the exceptions area (P5): the previous SDK's names must keep compiling.
using System;
using System.Threading.Tasks;
using BugseePlugin;

namespace MyApp
{
    internal static class ExceptionsProbe
    {
        internal static async Task Run()
        {
            try
            {
                throw new InvalidOperationException("boom");
            }
            catch (Exception e)
            {
                _ = Bugsee.LogException(e);                      // old call site (was void): inside an async method it now needs a discard, see docs/facade/p5-exceptions-reports.md
                bool filed = await Bugsee.LogException(e, "payments");
                await Bugsee.LogUnhandledException(e);
                _ = filed;
            }

            Bugsee.Assert(1 + 1 == 2, "math", "Probe.cs");
            Bugsee.Assert(false);

            Bugsee.HandleTaskExceptions = true;                  // old property, still a read/write bool
            bool handling = Bugsee.HandleTaskExceptions;
            Bugsee.InstallExceptionHandlers();
            Bugsee.InstallExceptionHandlers(BugseeExceptionHandlers.All);
            Bugsee.InstallExceptionHandlers(BugseeExceptionHandlers.AppDomain | BugseeExceptionHandlers.UnobservedTask);
            Bugsee.InstallExceptionHandlers(BugseeExceptionHandlers.Default | BugseeExceptionHandlers.DoNotAbort);
            Bugsee.UninstallExceptionHandlers();
            _ = handling;

            IBugsee instance = Bugsee.GetInstance();
            await instance.LogException(new Exception());
            instance.Assert(true);
            instance.HandleTaskExceptions = false;
        }
    }
}
