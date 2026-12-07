using BugseePlugin;

namespace Bugsee.Playground.Core;

public enum AppearanceArea
{
    Report,
    Feedback,
}

public enum AppearancePreset
{
    Dark,
    Pink,
    Reset,
}

public enum AppearanceKind
{
    Color,
    Text,
}

/// <summary>One property of <c>Bugsee.Appearance.Report</c> or <c>Bugsee.Appearance.Feedback</c>. A platform without it ignores the set (one debug warning).</summary>
public sealed record AppearanceProperty(AppearanceArea Area, string Name, AppearanceKind Kind, bool OnAndroid, bool OnIos)
{
    /// <summary>The call prefix, for example <c>Bugsee.Appearance.Feedback.BackgroundColor</c>.</summary>
    public string Path => $"Bugsee.Appearance.{Area}.{Name}";

    public string PlatformNote => OnAndroid && OnIos ? "both platforms" : OnAndroid ? "Android only (ignored on iOS)" : "iOS only (ignored on Android)";
}

/// <summary>Every appearance property of the facade, presets over them and a colour parser. Uses reflection so a new property cannot be missed.</summary>
public static class AppearanceCatalog
{
    // Which platform lacks a name: the "Platforms:" remarks of IBugseeReportAppearance / IBugseeFeedbackAppearance (a test compares them with the XML docs).
    private static readonly HashSet<string> NotOnIos = new()
    {
        "Report.ActionBarButtonBackgroundClickedColor", "Report.ActionBarColor", "Report.ActionBarTextColor", "Report.EditTextBackgroundColor", "Report.HintColor",
        "Report.SeverityLabelActiveColor", "Feedback.ActionBarColor", "Feedback.ActionBarButtonBackgroundClickedColor", "Feedback.DateTextColor",
        "Feedback.EmailSkipTextColor", "Feedback.EmailSkipBackgroundClickedColor", "Feedback.EmailContinueClickedColor", "Feedback.InputTextHintColor",
        "Feedback.BottomDelimiterColor", "Feedback.LoadingBarBackgroundColor", "Feedback.LoadingTextColor", "Feedback.ErrorTextColor",
        "Feedback.VersionChangedBackgroundColor", "Feedback.VersionChangedTextColor",
    };

    private static readonly HashSet<string> NotOnAndroid = new()
    {
        "Report.CellBackgroundColor", "Report.CloseButtonColor", "Report.NavigationBarColor", "Report.PlaceholderColor", "Report.SendButtonColor",
        "Feedback.BarsColor", "Feedback.EmailSkipColor", "Feedback.InputBackgroundColor", "Feedback.CloseButtonColor", "Feedback.NavigationBarColor",
    };

    private static readonly Dictionary<AppearanceArea, Type> Types = new()
    {
        [AppearanceArea.Report] = typeof(IBugseeReportAppearance),
        [AppearanceArea.Feedback] = typeof(IBugseeFeedbackAppearance),
    };

    public static IReadOnlyList<AppearanceProperty> Properties { get; } = Types
        .SelectMany(t => t.Value.GetProperties().OrderBy(p => p.Name, StringComparer.Ordinal).Select(p => new AppearanceProperty(
            t.Key, p.Name, p.PropertyType == typeof(string) ? AppearanceKind.Text : AppearanceKind.Color,
            !NotOnAndroid.Contains(t.Key + "." + p.Name), !NotOnIos.Contains(t.Key + "." + p.Name))))
        .ToArray();

    public static IReadOnlyList<AppearanceProperty> For(AppearanceArea area) => Properties.Where(p => p.Area == area).ToArray();

    public static void Apply(IBugseeAppearance appearance, AppearancePreset preset)
    {
        if (preset == AppearancePreset.Reset)
        {
            foreach (var p in Properties)
            {
                Write(appearance, p, null);
            }
            return;
        }
        var theme = preset == AppearancePreset.Dark ? Dark : Pink;
        foreach (var (key, value) in theme)
        {
            var p = Properties.Single(x => x.Area + "." + x.Name == key);
            Write(appearance, p, value);
        }
    }

    public static void SetColor(IBugseeAppearance appearance, AppearanceProperty property, BugseeColor? color)
    {
        if (property.Kind != AppearanceKind.Color)
        {
            throw new ArgumentException(property.Name + " is a text property.", nameof(property));
        }
        Write(appearance, property, color);
    }

    public static void SetText(IBugseeAppearance appearance, AppearanceProperty property, string? text)
    {
        if (property.Kind != AppearanceKind.Text)
        {
            throw new ArgumentException(property.Name + " is a colour property.", nameof(property));
        }
        Write(appearance, property, text);
    }

    /// <summary>"#RRGGBB" (opaque), "#AARRGGBB" or the same without "#"; false for anything else.</summary>
    public static bool TryParseColor(string? text, out BugseeColor color)
    {
        color = default;
        var t = text?.Trim().TrimStart('#');
        if (t is null || (t.Length != 6 && t.Length != 8) || !t.All(Uri.IsHexDigit))
        {
            return false;
        }
        var v = Convert.ToUInt32(t, 16);
        color = BugseeColor.FromArgb(unchecked((int)(t.Length == 6 ? 0xFF000000u | v : v)));
        return true;
    }

    private static void Write(IBugseeAppearance appearance, AppearanceProperty p, object? value)
    {
        object target = p.Area == AppearanceArea.Report ? appearance.Report : appearance.Feedback;
        Types[p.Area].GetProperty(p.Name)!.SetValue(target, value);
    }

    private static BugseeColor C(int rgb) => BugseeColor.FromArgb(unchecked((int)(0xFF000000u | (uint)rgb)));

    private static readonly Dictionary<string, object?> Dark = new()
    {
        ["Feedback.BackgroundColor"] = C(0x141428), ["Feedback.BarsColor"] = C(0x0A0A1E), ["Feedback.NavigationBarColor"] = C(0x0A0A1E),
        ["Feedback.ActionBarColor"] = C(0x0A0A1E), ["Feedback.IncomingBubbleColor"] = C(0x2A2A44), ["Feedback.OutgoingBubbleColor"] = C(0x3D5AFE),
        ["Feedback.IncomingTextColor"] = C(0xE8EAED), ["Feedback.OutgoingTextColor"] = C(0xFFFFFF), ["Feedback.TitleTextColor"] = C(0xFFFFFF),
        ["Feedback.DateTextColor"] = C(0x9AA5B1), ["Feedback.InputBackgroundColor"] = C(0x1E1E36), ["Feedback.InputTextColor"] = C(0xFFFFFF),
        ["Feedback.InputTextHintColor"] = C(0x8A93A0), ["Feedback.EmailBackgroundColor"] = C(0x1E1E36),
        ["Report.BackgroundColor"] = C(0x141428), ["Report.TextColor"] = C(0xE8EAED), ["Report.ActionBarColor"] = C(0x0A0A1E),
        ["Report.ActionBarTextColor"] = C(0xFFFFFF), ["Report.NavigationBarColor"] = C(0x0A0A1E), ["Report.CellBackgroundColor"] = C(0x1E1E36),
        ["Report.EditTextBackgroundColor"] = C(0x1E1E36), ["Report.HintColor"] = C(0x8A93A0), ["Report.PlaceholderColor"] = C(0x8A93A0),
        ["Report.VersionColor"] = C(0x9AA5B1),
    };

    private static readonly Dictionary<string, object?> Pink = new()
    {
        ["Feedback.BackgroundColor"] = C(0xFFF0F5), ["Feedback.BarsColor"] = C(0xE91E8C), ["Feedback.NavigationBarColor"] = C(0xE91E8C),
        ["Feedback.ActionBarColor"] = C(0xE91E8C), ["Feedback.IncomingBubbleColor"] = C(0xFFD6E7), ["Feedback.OutgoingBubbleColor"] = C(0xE91E8C),
        ["Feedback.IncomingTextColor"] = C(0x4A1230), ["Feedback.OutgoingTextColor"] = C(0xFFFFFF), ["Feedback.TitleTextColor"] = C(0xFFFFFF),
        ["Feedback.DateTextColor"] = C(0x9C4A72), ["Feedback.InputBackgroundColor"] = C(0xFFFFFF), ["Feedback.InputTextColor"] = C(0x4A1230),
        ["Feedback.InputTextHintColor"] = C(0xC07A9C), ["Feedback.EmailBackgroundColor"] = C(0xFFFFFF),
        ["Report.BackgroundColor"] = C(0xFFF0F5), ["Report.TextColor"] = C(0x4A1230), ["Report.ActionBarColor"] = C(0xE91E8C),
        ["Report.ActionBarTextColor"] = C(0xFFFFFF), ["Report.NavigationBarColor"] = C(0xE91E8C), ["Report.CellBackgroundColor"] = C(0xFFFFFF),
        ["Report.EditTextBackgroundColor"] = C(0xFFFFFF), ["Report.HintColor"] = C(0xC07A9C), ["Report.PlaceholderColor"] = C(0xC07A9C),
        ["Report.VersionColor"] = C(0x9C4A72),
        ["Report.SummaryPlaceholder"] = "What went wrong?", ["Report.DescriptionPlaceholder"] = "Tell us more", ["Report.LabelsPlaceholder"] = "Labels (comma separated)",
        ["Report.EmailPlaceholder"] = "Your e-mail (optional)",
    };
}
