// Old-style customer code for the data area (user identifier, attributes, events, traces, logs). It must keep building
// with only CS0618 (obsolete) warnings; see docs/facade/design-rules.md, "Consumer compile".
using System.Collections.Generic;
using BugseePlugin;

namespace MyApp
{
    internal static class DataProbe
    {
        internal static void Run()
        {
#pragma warning disable CS0618
            Bugsee.Email = "user@example.test";
            string? email = Bugsee.Email;
            _ = email;
#pragma warning restore CS0618
            Bugsee.SetUserIdentifier("user-1");
            string? id = Bugsee.GetUserIdentifier();
            Bugsee.ClearUserIdentifier();
            _ = id;

            bool set = Bugsee.SetAttribute("plan", "pro");
            Bugsee.SetAttribute("count", 3);
            object? value = Bugsee.GetAttribute("plan");
            bool typed = Bugsee.GetAttribute<string>("plan", out string? plan);
            bool cleared = Bugsee.ClearAttribute("plan");
            bool all = Bugsee.ClearAllAttributes();
            IReadOnlyDictionary<string, object> every = Bugsee.GetAllAttributes();
            _ = (set, value, typed, plan, cleared, all, every);

            Bugsee.Event("purchase");
            bool accepted = Bugsee.Event("purchase", new Dictionary<string, object?> { ["sku"] = "x1", ["qty"] = 2 });
            var oldStyle = new Dictionary<string, object> { ["sku"] = "x1", ["qty"] = 2 };
            bool acceptedOld = Bugsee.Event("purchase", oldStyle);
            IDictionary<string, object> oldInterface = oldStyle;
            bool acceptedIface = Bugsee.GetInstance().Event("purchase", oldInterface);
            _ = (acceptedOld, acceptedIface);
            Bugsee.Trace("latency", 12.5);
            Bugsee.Log("hello");
            Bugsee.Log("careful", BugseeLogLevel.Warning);
            bool crumb = Bugsee.AddBreadcrumb(new BugseeBreadcrumb("opened settings", "navigation", BreadcrumbLevel.Info));
            bool notified = Bugsee.Notify("Build finished", "ok", BugseeSeverityLevel.Low, new Dictionary<string, string> { ["k"] = "v" });
            _ = (accepted, crumb, notified);

            IBugsee instance = Bugsee.GetInstance();
            instance.SetAttribute("a", true);
            instance.Event("e");
        }
    }
}
