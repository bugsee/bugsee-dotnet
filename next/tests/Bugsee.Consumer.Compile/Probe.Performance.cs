// Customer code for the spans area.
using BugseePlugin;

namespace MyApp
{
    internal static class PerformanceProbe
    {
        internal static void Run()
        {
            IBugseeTransaction tx = Bugsee.StartTransaction("checkout", "ui.load");
            using (IBugseeSpan span = Bugsee.StartSpan("db.query", "select"))
            {
                span.SetAttribute("rows", 3).SetStatus(BugseeSpanStatus.Ok);
                IBugseeSpan child = span.StartChild("parse");
                child.Finish(BugseeSpanStatus.Error);
            }
            IBugseeSpan? active = Bugsee.GetActiveSpan();
            active?.SetName("x");
            tx.Finish();
        }
    }
}
