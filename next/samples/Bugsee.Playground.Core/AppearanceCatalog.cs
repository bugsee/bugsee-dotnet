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
    public static IReadOnlyList<AppearanceProperty> Properties => throw new NotImplementedException();

    public static IReadOnlyList<AppearanceProperty> For(AppearanceArea area) => throw new NotImplementedException();

    public static void Apply(IBugseeAppearance appearance, AppearancePreset preset) => throw new NotImplementedException();

    public static void SetColor(IBugseeAppearance appearance, AppearanceProperty property, BugseeColor? color) => throw new NotImplementedException();

    public static void SetText(IBugseeAppearance appearance, AppearanceProperty property, string? text) => throw new NotImplementedException();

    /// <summary>"#RRGGBB" (opaque), "#AARRGGBB" or the same without "#"; false for anything else.</summary>
    public static bool TryParseColor(string? text, out BugseeColor color) => throw new NotImplementedException();
}
