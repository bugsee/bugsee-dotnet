using BugseePlugin;

namespace Bugsee.Playground.Core;

using Bugsee = BugseePlugin.Bugsee;

/// <summary>A read of an attribute and what it returns. <see cref="Run"/> performs the exact <see cref="CallText"/> and formats the outcome.</summary>
/// <param name="Result">What <see cref="Run"/> returns when pg_int = 42, pg_long = 9_000_000_000 and pg_double = 3.14 are set (verified by tests on the in-memory facade).</param>
public sealed record AttributeProbe(string Key, string Label, string CallText, string Result, string Why, Func<string> Run);

public static class AttributeProbes
{
    public static IReadOnlyList<AttributeProbe> All { get; } = new[]
    {
        new AttributeProbe("untyped", "Get int", "Bugsee.GetAttribute(\"pg_int\")", "42", "the stored value, boxed",
            () => Format(Bugsee.GetAttribute("pg_int"))),
        new AttributeProbe("missing", "Get missing", "Bugsee.GetAttribute(\"pg_missing\")", "null", "no such attribute",
            () => Format(Bugsee.GetAttribute("pg_missing"))),
        new AttributeProbe("typed-int", "Get int as int", "Bugsee.GetAttribute<int>(\"pg_int\", out var v)", "True, 42", "the stored type",
            () => Typed<int>("pg_int")),
        new AttributeProbe("typed-widen", "Get int as long", "Bugsee.GetAttribute<long>(\"pg_int\", out var v)", "True, 42", "a number converts when the conversion is exact",
            () => Typed<long>("pg_int")),
        new AttributeProbe("typed-narrow", "Get 42 as byte", "Bugsee.GetAttribute<byte>(\"pg_int\", out var v)", "True, 42", "42 fits a byte, so the conversion is exact",
            () => Typed<byte>("pg_int")),
        new AttributeProbe("typed-overflow", "Get 9e9 as int", "Bugsee.GetAttribute<int>(\"pg_long\", out var v)", "False, 0", "9_000_000_000 overflows an int: no conversion",
            () => Typed<int>("pg_long")),
        new AttributeProbe("typed-truncate", "Get 3.14 as int", "Bugsee.GetAttribute<int>(\"pg_double\", out var v)", "False, 0", "3.14 would lose its fraction: no conversion",
            () => Typed<int>("pg_double")),
        new AttributeProbe("typed-wrong", "Get int as string", "Bugsee.GetAttribute<string>(\"pg_int\", out var v)", "False, null", "a number is never converted to text",
            () => Typed<string>("pg_int")),
    };

    private static string Format(object? value) => value is null ? "null" : Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)!;

    private static string Typed<T>(string name)
    {
        var ok = Bugsee.GetAttribute<T>(name, out var v);
        return $"{ok}, {Format(v)}";
    }
}

/// <summary>One breadcrumb button: the call text and the breadcrumb the same call builds.</summary>
public sealed record BreadcrumbSample(string Key, string Label, string CallText, Func<BugseeBreadcrumb> Create);

public static class BreadcrumbSamples
{
    /// <summary>One breadcrumb per <see cref="BreadcrumbLevel"/> (with category and data) plus a plain one with only a message.</summary>
    public static IReadOnlyList<BreadcrumbSample> All { get; } = Enum.GetValues<BreadcrumbLevel>()
        .Select(level => new BreadcrumbSample("level-" + level.ToString().ToLowerInvariant(), "Breadcrumb: " + level,
            $"Bugsee.AddBreadcrumb(new BugseeBreadcrumb(\"pg-crumb-{level.ToString().ToLowerInvariant()}\", \"nav\", BreadcrumbLevel.{level}, new Dictionary<string, object?> {{ [\"level\"] = \"{level}\" }}))",
            () => new BugseeBreadcrumb($"pg-crumb-{level.ToString().ToLowerInvariant()}", "nav", level, new Dictionary<string, object?> { ["level"] = level.ToString() })))
        .Append(new BreadcrumbSample("plain", "Breadcrumb: message only", "Bugsee.AddBreadcrumb(new BugseeBreadcrumb(\"pg-crumb-plain\"))", () => new BugseeBreadcrumb("pg-crumb-plain")))
        .ToArray();
}

/// <summary>Lines for the log after "Stop, then try an event".</summary>
public sealed record StopObservation(BugseeStatus Status, bool EventResult, bool SetAttributeResult, bool ClearAttributeResult);

public static class StopDemo
{
    public static IReadOnlyList<string> Describe(StopObservation observed)
    {
        var lines = new List<string> { $"status after Stop: {observed.Status}" };
        if (observed.Status != BugseeStatus.Stopped)
        {
            lines.Add($"status is {observed.Status}, not Stopped: nothing was stopped, so the calls below were not affected by the discard rule.");
        }
        lines.Add($"Bugsee.Event(\"pg-after-stop\") returned {observed.EventResult}: discarded by the facade, never sent, never queued for a later launch.");
        lines.Add($"Bugsee.SetAttribute(\"pg_after_stop\", 1) returned {observed.SetAttributeResult}: discarded, not stored.");
        lines.Add($"Bugsee.ClearAttribute(\"pg_after_stop\") returned {observed.ClearAttributeResult}: not discarded (a clear erases data, it does not record).");
        lines.Add("The bool of Event only means validated and handed to the SDK, so it is not proof of delivery. To record events again, launch again with the saved config (button below).");
        return lines;
    }
}

/// <summary>Log text for the feedback listeners.</summary>
public static class FeedbackEventFormatter
{
    private const int MaxText = 80;

    public static string NewMessages(string[]? messages)
    {
        if (messages is null || messages.Length == 0)
        {
            return "new feedback messages (0)";
        }
        return $"new feedback messages ({messages.Length}): " + string.Join(" | ", messages.Select(m => Quote(m)));
    }

    public static string MessageSent(string? message) => "feedback message sent: " + (message is null ? "null" : Quote(message));

    private static string Quote(string text) => "\"" + (text.Length > MaxText ? text[..MaxText] + "..." : text) + "\"";
}
