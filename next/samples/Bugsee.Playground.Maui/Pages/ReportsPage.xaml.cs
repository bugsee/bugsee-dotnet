using Bugsee.Playground.Core;
using BugseePlayground.Session;
using BugseePlayground.Ui;
using BugseePlugin;

namespace BugseePlayground;

// The app namespace is outside "Bugsee", but Bugsee.Playground.Core puts a namespace called Bugsee in scope; this alias (inside the namespace) wins over it.
using Bugsee = BugseePlugin.Bugsee;

/// <summary>Report dialog, upload, CreateReport, report handler presets, attachments, view hierarchy, Notify, appearance and the feedback package.
/// The descriptors live in <see cref="ReportsActions"/> (Core, tested); the logic of presets, edits and limits is in Core too.</summary>
public partial class ReportsPage : ContentPage
{
    private static readonly (ReportEditKind Kind, string Text, bool On)[] EditSwitches =
    {
        (ReportEditKind.Summary, "Set Summary", true),
        (ReportEditKind.Description, "Set Description", false),
        (ReportEditKind.Severity, "Set Severity (High)", false),
        (ReportEditKind.Labels, "Add labels playground, create-report", true),
        (ReportEditKind.Attribute, "Add attribute pg_report_attr", false),
        (ReportEditKind.AttachText, "Attach a text file", true),
        (ReportEditKind.AttachImage, "Attach a PNG image", false),
        (ReportEditKind.AttachTooLarge, "Attach a file of 3 MiB + 1 byte (refused)", false),
        (ReportEditKind.AttachBeyondCount, "Attach 6 small files (the 6th is refused)", false),
    };

    private static readonly (ReportHandlerPreset Preset, string Text, bool On)[] PresetSwitches =
    {
        (ReportHandlerPreset.AddLabels, "Add labels playground, handler", true),
        (ReportHandlerPreset.AttachText, "Attach a text file", false),
        (ReportHandlerPreset.AttachImage, "Attach a PNG image", false),
        (ReportHandlerPreset.AttachTooLarge, "Attach a file of 3 MiB + 1 byte (refused)", false),
        (ReportHandlerPreset.AttachBeyondCount, "Attach 6 small files (the 6th is refused)", false),
        (ReportHandlerPreset.Strip, "Strip: clear attachments and labels", false),
    };

    private readonly SessionService _session;
    private readonly Dictionary<ReportEditKind, ToggleRow> _editRows = new();
    private readonly Dictionary<ReportHandlerPreset, ToggleRow> _presetRows = new();
    private readonly Dictionary<AppearanceArea, (Picker Property, Entry Value, Label Line)> _appearance = new();

    public ReportsPage(SessionService session)
    {
        InitializeComponent();
        _session = session;
        SeverityPicker.ItemsSource = ReportInput.SeverityChoices.ToList();
        SeverityPicker.SelectedIndex = 0;

        BuildDialog();
        BuildCreate();
        BuildHandlers();
        BuildViewHierarchy();
        BuildNotify();
        BuildAppearance();
        BuildFeedback();
    }

    private ActionButton Button(string id) => new(ReportsActions.Get(id), Result.Log);

    private string? Summary => ReportInput.NullIfBlank(SummaryEntry.Text);

    private string? Description => ReportInput.NullIfBlank(DescriptionEditor.Text);

    private BugseeSeverityLevel? Severity => ReportInput.ParseSeverity(SeverityPicker.SelectedItem as string);

    private IReadOnlyList<string> Labels => ReportInput.ParseLabels(LabelsEntry.Text);

    private void BuildDialog()
    {
        DialogSection.Add(Button("reports.show").Does(() => Bugsee.ShowReport(Summary, Description, Severity, Labels)));
        DialogSection.Add(Button("reports.show.empty").Does(() => Bugsee.ShowReport()));
        DialogSection.Add(Button("reports.show.prefill").Does(() =>
            Bugsee.ShowReport("Checkout button does nothing", "Tapped Pay twice.", BugseeSeverityLevel.High, new[] { "playground", "checkout" })));
        DialogSection.Add(Button("reports.upload").Does(() => Bugsee.Upload(Summary, Description, Severity, Labels)));
        DialogSection.Add(Button("reports.upload.fixed").Does(() =>
            Bugsee.Upload("pg-upload", "Uploaded by the Playground", BugseeSeverityLevel.Medium, new[] { "playground" })));
    }

    private ReportEditKind Edits => _editRows.Where(r => r.Value.IsToggled).Aggregate(ReportEditKind.None, (acc, r) => acc | r.Key);

    private void BuildCreate()
    {
        foreach (var (kind, text, on) in EditSwitches)
        {
            var row = new ToggleRow { Text = text, IsToggled = on };
            _editRows[kind] = row;
            CreateSection.Add(row);
        }
        void log(string line) => Result.Log.Add("  " + line);

        CreateSection.Add(Button("reports.create").Does(() =>
        {
            var edits = Edits;
            Bugsee.CreateReport(r =>
            {
                if (r is null)
                {
                    Result.Log.Add("CreateReport: r is null (Bugsee is not launched)");
                    return;
                }
                ReportEditor.Apply(r, edits, log);
                Bugsee.Upload(r);
                Result.Log.Add("CreateReport: uploaded the edited report");
            });
        }));
        CreateSection.Add(Button("reports.create-async").ReturnsAsync(async () =>
        {
            var edits = Edits;
            var r = await Bugsee.CreateReportAsync(TimeSpan.FromSeconds(10));
            if (r is null)
            {
                return "null (not launched, or the 10 s timeout elapsed)";
            }
            ReportEditor.Apply(r, edits, log);
            Bugsee.Upload(r);
            return "uploaded the edited report";
        }));
        CreateSection.Add(Button("reports.create-async.timeout").ReturnsAsync(async () =>
            (await Bugsee.CreateReportAsync(TimeSpan.FromMilliseconds(1))) is null ? "null" : "a report object (not uploaded)"));
    }

    private void BuildHandlers()
    {
        foreach (var (preset, text, on) in PresetSwitches)
        {
            var row = new ToggleRow { Text = text, IsToggled = on };
            _presetRows[preset] = row;
            HandlerSection.Add(row);
        }
        var presets = () => _presetRows.Where(r => r.Value.IsToggled).Aggregate(ReportHandlerPreset.None, (acc, r) => acc | r.Key);
        HandlerSection.Add(Button("reports.handler").Does(() => { ReportHandlers.Inner = new PresetReportHandler(presets(), Result.Log.Add); ReportHandlers.Install(); }));
        HandlerSection.Add(Button("reports.handler.off").Does(() => { ReportHandlers.Inner = null; ReportHandlers.Install(); }));
        HandlerSection.Add(Button("reports.handler.attach").Does(() =>
            Bugsee.Upload("pg-handler", "Handler presets are applied after creation.", BugseeSeverityLevel.Low, new[] { "pg-handler" })));

#pragma warning disable CS0618 // SetAttachmentsHandler is obsolete (replaced by SetReportHandler); the Playground covers it anyway.
        HandlerSection.Add(Button("reports.attachments-handler").Does(() =>
            Bugsee.SetAttachmentsHandler(rep => new List<IBugseeAttachment> { new BugseeAttachment { Name = "auto.txt", DataString = "auto attachment" } })));
        HandlerSection.Add(Button("reports.attachments-handler.off").Does(() => Bugsee.SetAttachmentsHandler(null)));
#pragma warning restore CS0618
    }

    private void BuildViewHierarchy()
    {
        ViewSection.Add(Button("reports.view-hierarchy.capture").Does(() => Bugsee.CaptureViewHierarchy()));
        ViewSection.Add(Button("reports.view-hierarchy.capture.upload").Does(() =>
        {
            Bugsee.CaptureViewHierarchy();
            Bugsee.Upload("pg-view-hierarchy");
        }));
        ViewSection.Add(Button("reports.view-hierarchy.provider").Does(() => Bugsee.SetViewHierarchyProvider(new DemoViewHierarchyProvider())));
        ViewSection.Add(Button("reports.view-hierarchy.provider.off").Does(() => Bugsee.SetViewHierarchyProvider(null)));
    }

    private void BuildNotify()
    {
        NotifySection.Add(Button("reports.notify").Returns(() =>
            Bugsee.Notify("pg-notify", "body text", BugseeSeverityLevel.High, new Dictionary<string, string> { ["k"] = "v" }, urgent: true)));
        NotifySection.Add(Button("reports.notify.title").Returns(() => Bugsee.Notify("pg-notify-minimal")));
        NotifySection.Add(Button("reports.notify.invalid").Returns(() => Bugsee.Notify("")));
#pragma warning disable CS0618 // Email is obsolete (alias of the user identifier); the Playground covers it anyway.
        NotifySection.Add(Button("reports.email").Does(() => Bugsee.Email = "pg@example.com"));
        NotifySection.Add(Button("reports.email.get").Returns(() => Bugsee.Email));
#pragma warning restore CS0618
    }

    private void BuildAppearance()
    {
        AppearanceSection.Add(Button("reports.appearance.preset.dark").Does(() => AppearanceCatalog.Apply(Bugsee.Appearance, AppearancePreset.Dark)));
        AppearanceSection.Add(Button("reports.appearance.preset.pink").Does(() => AppearanceCatalog.Apply(Bugsee.Appearance, AppearancePreset.Pink)));
        AppearanceSection.Add(Button("reports.appearance.preset.reset").Does(() => AppearanceCatalog.Apply(Bugsee.Appearance, AppearancePreset.Reset)));
        AppearanceSection.Add(Button("reports.appearance.colors").Returns(() => BugseeColor.FromArgb(255, 0x33, 0x66, 0x99).ToHtmlHex()));

        foreach (var area in new[] { AppearanceArea.Report, AppearanceArea.Feedback })
        {
            var props = AppearanceCatalog.For(area).OrderBy(p => p.Kind).ThenBy(p => p.Name, StringComparer.Ordinal).ToList();
            var picker = new Picker { Title = area + " property", ItemsSource = props.Select(Describe).ToList(), AutomationId = "reports.appearance." + area.ToString().ToLowerInvariant() + ".property" };
            var value = new Entry { Text = "#336699", Placeholder = "#RRGGBB, #AARRGGBB or text; empty = null", AutomationId = "reports.appearance." + area.ToString().ToLowerInvariant() + ".value" };
            var line = Theme.Text(string.Empty, size: 12, mono: true);
            var note = Theme.Text(string.Empty, size: 12, muted: true);
            picker.SelectedIndex = 0;
            _appearance[area] = (picker, value, line);

            void refresh()
            {
                var p = props[Math.Max(picker.SelectedIndex, 0)];
                line.Text = CallFor(p, value.Text);
                note.Text = $"{p.Name}: {p.PlatformNote}" + (Supports(p) ? string.Empty : $". Ignored on this platform ({_session.Platform}): one debug warning, no effect.");
            }
            picker.SelectedIndexChanged += (_, _) => refresh();
            value.TextChanged += (_, _) => refresh();
            refresh();

            AppearanceSection.Add(picker);
            AppearanceSection.Add(value);
            AppearanceSection.Add(note);
            AppearanceSection.Add(line);
            var id = "reports.appearance." + area.ToString().ToLowerInvariant();
            AppearanceSection.Add(Button(id).Does(() => ApplyProperty(props[Math.Max(picker.SelectedIndex, 0)], value.Text)));
        }
    }

    private bool Supports(AppearanceProperty p) => _session.Platform == PlaygroundPlatform.Android ? p.OnAndroid : p.OnIos;

    private string Describe(AppearanceProperty p) => $"{p.Name} ({(p.OnAndroid && p.OnIos ? "both" : p.OnAndroid ? "Android only" : "iOS only")})";

    // The exact line that ApplyProperty runs, as text.
    private static string CallFor(AppearanceProperty p, string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return p.Path + " = null";
        }
        if (p.Kind == AppearanceKind.Text)
        {
            return p.Path + " = \"" + text + "\"";
        }
        return AppearanceCatalog.TryParseColor(text, out var c) ? $"{p.Path} = BugseeColor.FromArgb({c.A}, {c.R}, {c.G}, {c.B})" : "(not a colour: use #RRGGBB or #AARRGGBB)";
    }

    private static void ApplyProperty(AppearanceProperty p, string? text)
    {
        if (p.Kind == AppearanceKind.Text)
        {
            AppearanceCatalog.SetText(Bugsee.Appearance, p, string.IsNullOrEmpty(text) ? null : text);
        }
        else if (string.IsNullOrEmpty(text))
        {
            AppearanceCatalog.SetColor(Bugsee.Appearance, p, null);
        }
        else if (AppearanceCatalog.TryParseColor(text, out var c))
        {
            AppearanceCatalog.SetColor(Bugsee.Appearance, p, c);
        }
        else
        {
            throw new FormatException("not a colour: use #RRGGBB or #AARRGGBB");
        }
    }

    private void BuildFeedback()
    {
        FeedbackSection.Add(Button("reports.feedback.register").Returns(() => BugseeFeedback.Register()));
        FeedbackSection.Add(Button("reports.feedback.show").Does(() => Bugsee.ShowFeedbackUI()));
        FeedbackSection.Add(Button("reports.feedback.greeting").Does(() => Bugsee.SetFeedbackGreetingMessage("Hi from the Playground")));
        FeedbackSection.Add(Button("reports.feedback.greeting.clear").Does(() => Bugsee.SetFeedbackGreetingMessage(null)));
        FeedbackSection.Add(Button("reports.feedback.messages-handler").Does(() =>
            Bugsee.SetNewFeedbackMessagesHandler(messages => Result.Log.Add(FeedbackEventFormatter.NewMessages(messages)))));
        FeedbackSection.Add(Button("reports.feedback.messages-handler.off").Does(() => Bugsee.SetNewFeedbackMessagesHandler(null)));
        FeedbackSection.Add(Button("reports.feedback.message-sent").Does(() =>
        {
            BugseeFeedback.MessageSent -= OnMessageSent; // never subscribe twice
            BugseeFeedback.MessageSent += OnMessageSent;
        }));
        FeedbackSection.Add(Button("reports.feedback.message-sent.off").Does(() => BugseeFeedback.MessageSent -= OnMessageSent));
    }

    private void OnMessageSent(string message) => Result.Log.Add(FeedbackEventFormatter.MessageSent(message));
}
