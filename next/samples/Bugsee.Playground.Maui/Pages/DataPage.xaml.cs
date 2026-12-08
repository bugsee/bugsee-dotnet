using Bugsee.Playground.Core;
using BugseePlayground.Session;
using BugseePlayground.Ui;
using BugseePlugin;

namespace BugseePlayground;

// The app namespace is outside "Bugsee", but Bugsee.Playground.Core puts a namespace called Bugsee in scope; this alias (inside the namespace) wins over it.
using Bugsee = BugseePlugin.Bugsee;

/// <summary>User identifier, attributes, breadcrumbs, events, traces and the discard-after-Stop demo. The descriptors live in <see cref="DataActions"/> (Core, tested).</summary>
public partial class DataPage : ContentPage
{
    private readonly SessionService _session;

    public DataPage(SessionService session)
    {
        InitializeComponent();
        _session = session;

        UserSection.Add(Button("data.user.set").Does(() => Bugsee.SetUserIdentifier("pg-user")));
        UserSection.Add(Button("data.user.set.empty").Does(() => Bugsee.SetUserIdentifier("")));
        UserSection.Add(Button("data.user.get").Returns(() => Bugsee.GetUserIdentifier()));
        UserSection.Add(Button("data.user.clear").Does(() => Bugsee.ClearUserIdentifier()));

        foreach (var s in AttributeSamples.Valid)
        {
            AttributeSetSection.Add(Button("data.attr.set." + s.Key).Returns(() => Bugsee.SetAttribute(s.Name, s.Value)));
        }
        foreach (var s in AttributeSamples.Invalid)
        {
            AttributeInvalidSection.Add(Button("data.attr.set." + s.Key).Returns(() => Bugsee.SetAttribute(s.Name, s.Value)));
        }

        foreach (var p in AttributeProbes.All)
        {
            AttributeGetSection.Add(Button("data.attr.get." + p.Key).Returns(p.Run));
        }
        AttributeGetSection.Add(Button("data.attr.get-all").Returns(() => Bugsee.GetAllAttributes().ToDictionary(kv => kv.Key, kv => kv.Value)));
        AttributeGetSection.Add(Button("data.attr.clear").Returns(() => Bugsee.ClearAttribute("pg_string")));
        AttributeGetSection.Add(Button("data.attr.clear.empty").Returns(() => Bugsee.ClearAttribute("")));
        AttributeGetSection.Add(Button("data.attr.clear-all").Returns(() => Bugsee.ClearAllAttributes()));

        foreach (var b in BreadcrumbSamples.All)
        {
            BreadcrumbSection.Add(Button("data.breadcrumb.add." + b.Key.Replace("level-", string.Empty)).Returns(() => Bugsee.AddBreadcrumb(b.Create())));
        }

        EventSection.Add(Button("data.event").Returns(() => Bugsee.Event("pg-event")));
        EventSection.Add(Button("data.event.params").Returns(() =>
            Bugsee.Event("pg-event-params", new Dictionary<string, object> { ["n"] = 1, ["ok"] = true, ["s"] = "text" })));
        EventSection.Add(Button("data.event.nested").Returns(() =>
            Bugsee.Event("pg-event-nested", new Dictionary<string, object> { ["user"] = new Dictionary<string, object> { ["id"] = 7 }, ["tags"] = new[] { "a", "b" } })));
        EventSection.Add(Button("data.event.invalid").Returns(() =>
        {
            var d = new Dictionary<string, object>();
            d["self"] = d;
            return Bugsee.Event("pg-event-cycle", d);
        }));

        TraceSection.Add(Button("data.trace.int").Does(() => Bugsee.Trace("pg-trace", 42)));
        TraceSection.Add(Button("data.trace.string").Does(() => Bugsee.Trace("pg-trace-text", "state-a")));
        TraceSection.Add(Button("data.trace.bool").Does(() => Bugsee.Trace("pg-trace-flag", true)));

        StopSection.Add(Button("data.stop-demo").DoesAsync(StopThenTry));
        StopSection.Add(Button("data.stop-demo.relaunch").ReturnsAsync(async () =>
        {
            var outcome = await _session.LaunchAsync(_session.Config);
            return outcome.Result?.ToString() ?? outcome.Message;
        }));
    }

    private ActionButton Button(string id) => new(DataActions.Get(id), Result.Log);

    private async Task StopThenTry()
    {
        await Bugsee.Stop();
        var e = Bugsee.Event("pg-after-stop");
        var a = Bugsee.SetAttribute("pg_after_stop", 1);
        var c = Bugsee.ClearAttribute("pg_after_stop");
        // The log shows the newest line first, so add the explanation bottom-up to read it top-down.
        foreach (var line in StopDemo.Describe(new StopObservation(Bugsee.Status, e, a, c)).Reverse())
        {
            Result.Log.Add(line);
        }
    }
}
