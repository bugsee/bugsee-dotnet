namespace Bugsee.Playground.Core;

/// <summary>Every action of the Reports tab (reports and feedback) as a descriptor; the page attaches the calls. Ids extend the ids of <see cref="ApiCoverage"/>.</summary>
public static class ReportsActions
{
    private const string FieldsNote = "the Summary, Description, Severity and Labels fields above";

    public static IReadOnlyList<ActionDescriptor> All { get; } = new[]
    {
        // Report dialog
        D("reports.show", "Show report dialog (from the fields)", "Bugsee.ShowReport(summary, description, severity, labels)",
            "The native report dialog opens with " + FieldsNote + " prefilled (a blank field stays empty). Send uploads a Bug report with them."),
        D("reports.show.empty", "Show report dialog (empty)", "Bugsee.ShowReport()", "The native report dialog opens with empty fields."),
        D("reports.show.prefill", "Show report dialog (fixed prefill)",
            "Bugsee.ShowReport(\"Checkout button does nothing\", \"Tapped Pay twice.\", BugseeSeverityLevel.High, new[] { \"playground\", \"checkout\" })",
            "The dialog opens with that summary and description, severity High and labels playground and checkout. Nothing happens before launch."),
        D("reports.upload", "Upload report (from the fields)", "Bugsee.Upload(summary, description, severity, labels)",
            "No UI. A Bug report with " + FieldsNote + " appears on the dashboard."),
        D("reports.upload.fixed", "Upload report (fixed)",
            "Bugsee.Upload(\"pg-upload\", \"Uploaded by the Playground\", BugseeSeverityLevel.Medium, new[] { \"playground\" })",
            "No UI. A Bug report pg-upload, severity Medium, label playground appears on the dashboard."),

        // CreateReport
        D("reports.create", "Create report (callback), edit, upload", "Bugsee.CreateReport(r => { ReportEditor.Apply(r!, edits, log); Bugsee.Upload(r!); })",
            "The log lists each edit the switches above made (ReportEditor, Playground.Core, sets Summary, Description, Severity, Labels, Attributes, Attachments), then one report is uploaded with them. "
            + "Attachment limits (5 files, 3 MiB each) are applied at Upload: the log says which files are expected to be refused. r is null before launch. On iOS a second CreateReport may hit a known cocoa issue."),
        D("reports.create-async", "Create report (async), edit, upload",
            "var r = await Bugsee.CreateReportAsync(TimeSpan.FromSeconds(10)); ReportEditor.Apply(r!, edits, log); Bugsee.Upload(r!)",
            "Same edits as the callback variant; the log says uploaded, or null when Bugsee is not launched or the 10 s timeout elapsed."),
        D("reports.create-async.timeout", "Create report (async), 1 ms timeout", "await Bugsee.CreateReportAsync(TimeSpan.FromMilliseconds(1))",
            "Logs null when the SDK needs longer than 1 ms (usual); a report object when it was fast enough. Nothing is uploaded."),

        // Handlers
        D("reports.handler", "Install report handler (presets above)", "Bugsee.SetReportHandler(tagger)  // tagger forwards to new PresetReportHandler(presets, log)",
            "Every later report is edited after creation by the presets switched on (labels playground and handler, attachments, strip). The log shows each AddAttachment result. On iOS the proxy reads Labels as empty, so AddLabels replaces existing labels."),
        D("reports.handler.off", "Remove report handler", "Bugsee.SetReportHandler(tagger)  // the presets are dropped; the tagger of the labelled LogException demos stays installed (one handler only)", "Later reports are not edited by the presets. Reports of the labelled LogException demos (Errors tab, shop declined) still get their labels and severity."),
        D("reports.handler.attach", "Upload a report to run the handler",
            "Bugsee.Upload(\"pg-handler\", \"Handler presets are applied after creation.\", BugseeSeverityLevel.Low, new[] { \"pg-handler\" })  // then the handler runs report.AddAttachment(bytes, name, mime) / ClearAttachments()",
            "The log shows handler before and after lines and, per attachment, accepted (true) or refused (false: over 3 MiB or past the 5th file). The report on the dashboard carries only the accepted files."),
        D("reports.attachments-handler", "Install attachments handler (obsolete API)",
            "Bugsee.SetAttachmentsHandler(rep => new List<IBugseeAttachment> { new BugseeAttachment { Name = \"auto.txt\", DataString = \"auto attachment\" } })",
            "Every later report carries auto.txt. The member is [Obsolete]; SetReportHandler is the replacement."),
        D("reports.attachments-handler.off", "Remove attachments handler", "Bugsee.SetAttachmentsHandler(null)", "Later reports no longer get auto.txt."),

        // View hierarchy
        D("reports.view-hierarchy.capture", "Capture view hierarchy", "Bugsee.CaptureViewHierarchy()",
            "Logs ok. The next report carries a View hierarchy tab with the current screen, when the launch option ViewHierarchyEnabled is on (Setup, advanced). Does not upload by itself."),
        D("reports.view-hierarchy.capture.upload", "Capture view hierarchy, then upload",
            "Bugsee.CaptureViewHierarchy(); Bugsee.Upload(\"pg-view-hierarchy\")",
            "A report pg-view-hierarchy with a View hierarchy tab showing the pages, layouts and controls of this screen (Bugsee.Maui adds the managed tree). Needs ViewHierarchyEnabled."),

        D("reports.view-hierarchy.provider", "Install a demo view-hierarchy provider",
            "Bugsee.SetViewHierarchyProvider(new DemoViewHierarchyProvider())",
            "Logs ok. The next CaptureViewHierarchy report shows a tree from the demo provider (framework \"playground\": a window, a page, two views and a secure box) instead of the MAUI tree."),
        D("reports.view-hierarchy.provider.off", "Remove the view-hierarchy provider", "Bugsee.SetViewHierarchyProvider(null)",
            "Logs ok. Later captures carry only the native tree (no managed tree) until the app restarts, because Bugsee.Maui installs its provider at startup."),

        // Notify and e-mail
        D("reports.notify", "Notify (full)",
            "Bugsee.Notify(\"pg-notify\", \"body text\", BugseeSeverityLevel.High, new Dictionary<string, string> { [\"k\"] = \"v\" }, urgent: true)",
            "Logs True: validated and handed to the SDK (not proof of delivery). A notification pg-notify, severity High, field k=v, urgent, appears on the dashboard."),
        D("reports.notify.title", "Notify (title only)", "Bugsee.Notify(\"pg-notify-minimal\")", "Logs True. A notification with only a title appears on the dashboard."),
        D("reports.notify.invalid", "Notify (empty title)", "Bugsee.Notify(\"\")", "Logs False: the title is required. Nothing is sent and nothing throws."),
        D("reports.email", "Set e-mail (obsolete API)", "Bugsee.Email = \"pg@example.com\"", "The e-mail (the user identifier alias) shows on later reports. Same value as the user identifier on the Data tab."),
        D("reports.email.get", "Get e-mail", "Bugsee.Email", "Logs the value set above, or null."),

        // Appearance
        D("reports.appearance.preset.dark", "Appearance preset: Dark", "AppearanceCatalog.Apply(Bugsee.Appearance, AppearancePreset.Dark)",
            "Sets about 22 report and feedback colours to a dark theme (names a platform lacks are ignored). Open the report dialog or the feedback UI to see it."),
        D("reports.appearance.preset.pink", "Appearance preset: Pink", "AppearanceCatalog.Apply(Bugsee.Appearance, AppearancePreset.Pink)",
            "Pink theme plus the placeholders What went wrong?, Tell us more, Labels (comma separated), Your e-mail (optional). Open the report dialog to see them."),
        D("reports.appearance.preset.reset", "Appearance preset: Reset", "AppearanceCatalog.Apply(Bugsee.Appearance, AppearancePreset.Reset)",
            "Sets every report and feedback appearance property to null: the SDK defaults come back on the next dialog."),
        D("reports.appearance.report", "Set the selected Report property", "Bugsee.Appearance.Report.<property> = <colour or text>  // IBugseeReportAppearance; the exact line is shown under the pickers",
            "The report dialog uses the value. Some properties are Android only or iOS only (the note under the picker says which): a platform without the name ignores the set with one debug warning."),
        D("reports.appearance.feedback", "Set the selected Feedback property", "Bugsee.Appearance.Feedback.<property> = <colour>  // IBugseeFeedbackAppearance; the exact line is shown under the pickers",
            "The feedback UI uses the colour. Some properties are Android only or iOS only (the note under the picker says which): a platform without the name ignores the set with one debug warning."),
        D("reports.appearance.colors", "Colour helper readout", "BugseeColor.FromArgb(255, 0x33, 0x66, 0x99).ToHtmlHex()", "Logs \"#336699\" (ToHex() would give \"#FF336699\")."),

        // Feedback package
        D("reports.feedback.register", "Register the feedback add-on", "BugseeFeedback.Register()",
            "Logs True when the native feedback add-on is present and registered (it also registers at start-up). ShowFeedbackUI does nothing without it."),
        D("reports.feedback.show", "Show feedback UI", "Bugsee.ShowFeedbackUI()", "The native feedback chat opens. Log shows ok; nothing opens before launch."),
        D("reports.feedback.greeting", "Set greeting message", "Bugsee.SetFeedbackGreetingMessage(\"Hi from the Playground\")", "The chat shows that greeting at the top the next time it opens."),
        D("reports.feedback.greeting.clear", "Clear greeting message", "Bugsee.SetFeedbackGreetingMessage(null)", "The chat shows the default greeting again."),
        D("reports.feedback.messages-handler", "Listen for new feedback messages", "Bugsee.SetNewFeedbackMessagesHandler(messages => log(FeedbackEventFormatter.NewMessages(messages)))",
            "A \"new feedback messages (n)\" line appears in the log when someone replies from the dashboard (needs a reply and the app open)."),
        D("reports.feedback.messages-handler.off", "Stop listening for new messages", "Bugsee.SetNewFeedbackMessagesHandler(null)", "Replies no longer reach the log."),
        D("reports.feedback.message-sent", "Listen for sent messages", "BugseeFeedback.MessageSent += OnMessageSent",
            "A \"feedback message sent\" line appears in the log after you send a message in the feedback UI."),
        D("reports.feedback.message-sent.off", "Stop listening for sent messages", "BugseeFeedback.MessageSent -= OnMessageSent", "Sent messages no longer reach the log."),
    };

    public static ActionDescriptor Get(string id) => All.Single(a => a.Id == id);

    private static ActionDescriptor D(string id, string label, string call, string expect) => new(id, label, call, expect);
}

/// <summary>Every action of the Data tab as a descriptor; the page attaches the calls. Ids extend the ids of <see cref="ApiCoverage"/>.</summary>
public static class DataActions
{
    public static IReadOnlyList<ActionDescriptor> All { get; } = Build();

    public static ActionDescriptor Get(string id) => All.Single(a => a.Id == id);

    private static List<ActionDescriptor> Build()
    {
        var list = new List<ActionDescriptor>
        {
            // User
            D("data.user.set", "Set user identifier", "Bugsee.SetUserIdentifier(\"pg-user\")", "Later reports show the user pg-user. Works before launch too."),
            D("data.user.set.empty", "Set empty user identifier", "Bugsee.SetUserIdentifier(\"\")", "Same as clearing: GetUserIdentifier then logs null. Not discarded after a Stop."),
            D("data.user.get", "Get user identifier", "Bugsee.GetUserIdentifier()", "Logs \"pg-user\" after Set, null after Clear."),
            D("data.user.clear", "Clear user identifier", "Bugsee.ClearUserIdentifier()", "Later reports show no user; GetUserIdentifier logs null."),
        };

        // Attributes: set (every value type, then the invalid ones)
        foreach (var s in AttributeSamples.All)
        {
            list.Add(D("data.attr.set." + s.Key, "Set attribute: " + s.Label, s.CallText,
                s.Accepted
                    ? $"Logs True ({s.Why}). The attribute {s.Name} shows in Get all and on later reports."
                    : $"Logs False ({s.Why}), one debug warning, nothing stored and nothing throws."));
        }
        foreach (var p in AttributeProbes.All)
        {
            list.Add(D("data.attr.get." + p.Key, "Get attribute: " + p.Label, p.CallText + "  // logs \"ok, value\"",
                $"Logs {p.Result} ({p.Why}). Needs the attribute from the matching Set button (pg_int, pg_long, pg_double)."));
        }
        list.Add(D("data.attr.get-all", "Get all attributes", "Bugsee.GetAllAttributes()", "Logs a dictionary of every attribute set so far ({pg_int: 42, ...}). It is a copy."));
        list.Add(D("data.attr.clear", "Clear one attribute", "Bugsee.ClearAttribute(\"pg_string\")", "Logs True. pg_string is gone from Get all and from later reports."));
        list.Add(D("data.attr.clear.empty", "Clear attribute with an empty name", "Bugsee.ClearAttribute(\"\")", "Logs False: an empty name is rejected locally. Nothing throws."));
        list.Add(D("data.attr.clear-all", "Clear all attributes", "Bugsee.ClearAllAttributes()", "Logs True. Get all then logs {}."));

        // Breadcrumbs
        foreach (var b in BreadcrumbSamples.All)
        {
            var c = b.Create();
            list.Add(D("data.breadcrumb.add." + b.Key.Replace("level-", string.Empty), b.Label, b.CallText,
                c.Category is null
                    ? "Logs True (validated and handed to the SDK). The report's Breadcrumbs show pg-crumb-plain at level Info, no category, no data."
                    : $"Logs True (validated and handed to the SDK). The report's Breadcrumbs show {c.Text}, category nav, level {c.Level}, data level={c.Level}."));
        }

        // Events
        list.Add(D("data.event", "Event without parameters", "Bugsee.Event(\"pg-event\")", "Logs True (validated and handed to the SDK). The report timeline shows the event pg-event."));
        list.Add(D("data.event.params", "Event with parameters", "Bugsee.Event(\"pg-event-params\", new Dictionary<string, object> { [\"n\"] = 1, [\"ok\"] = true, [\"s\"] = \"text\" })",
            "Logs True. The timeline shows pg-event-params with n=1, ok=true, s=text."));
        list.Add(D("data.event.nested", "Event with nested parameters",
            "Bugsee.Event(\"pg-event-nested\", new Dictionary<string, object> { [\"user\"] = new Dictionary<string, object> { [\"id\"] = 7 }, [\"tags\"] = new[] { \"a\", \"b\" } })",
            "Logs True. The timeline shows pg-event-nested with a nested user object and a tags list."));
        list.Add(D("data.event.invalid", "Event with a self-referencing parameter",
            "var d = new Dictionary<string, object>(); d[\"self\"] = d; Bugsee.Event(\"pg-event-cycle\", d)",
            "Logs False: a cycle exceeds the 16 container levels, so the whole event is dropped (a bad payload never sends part of it). Nothing throws."));

        // Traces
        list.Add(D("data.trace.int", "Trace an int", "Bugsee.Trace(\"pg-trace\", 42)", "Logs ok. The report shows the trace series pg-trace = 42."));
        list.Add(D("data.trace.string", "Trace a string", "Bugsee.Trace(\"pg-trace-text\", \"state-a\")", "Logs ok. The report shows the trace series pg-trace-text = state-a."));
        list.Add(D("data.trace.bool", "Trace a bool", "Bugsee.Trace(\"pg-trace-flag\", true)", "Logs ok. The report shows the trace series pg-trace-flag = true."));

        // After Stop
        list.Add(new ActionDescriptor("data.stop-demo", "Stop, then try an event",
            "await Bugsee.Stop(); Bugsee.Event(\"pg-after-stop\"); Bugsee.SetAttribute(\"pg_after_stop\", 1); Bugsee.ClearAttribute(\"pg_after_stop\")",
            "Status becomes Stopped. The log then says: Event and SetAttribute are discarded by the facade (never sent, never queued for a later launch), ClearAttribute is not discarded. Capture stops until you launch again.",
            destructive: true));
        list.Add(D("data.stop-demo.relaunch", "Launch again with the saved config", "await Bugsee.LaunchAsync(token, options)  // the saved Setup config",
            "Status goes Launching, then Launched; calls are recorded again. Events made while stopped stay discarded."));
        return list;
    }

    private static ActionDescriptor D(string id, string label, string call, string expect) => new(id, label, call, expect);
}
