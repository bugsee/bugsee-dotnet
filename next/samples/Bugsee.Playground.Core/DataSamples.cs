using BugseePlugin;

namespace Bugsee.Playground.Core;

/// <summary>A read of an attribute and what it returns. <see cref="Run"/> performs the exact <see cref="CallText"/> and formats the outcome.</summary>
/// <param name="Result">What <see cref="Run"/> returns when pg_int = 42, pg_long = 9_000_000_000 and pg_double = 3.14 are set (verified by tests on the in-memory facade).</param>
public sealed record AttributeProbe(string Key, string Label, string CallText, string Result, string Why, Func<string> Run);

public static class AttributeProbes
{
    public static IReadOnlyList<AttributeProbe> All => throw new NotImplementedException();
}

/// <summary>One breadcrumb button: the call text and the breadcrumb the same call builds.</summary>
public sealed record BreadcrumbSample(string Key, string Label, string CallText, Func<BugseeBreadcrumb> Create);

public static class BreadcrumbSamples
{
    /// <summary>One breadcrumb per <see cref="BreadcrumbLevel"/> (with category and data) plus a plain one with only a message.</summary>
    public static IReadOnlyList<BreadcrumbSample> All => throw new NotImplementedException();
}

/// <summary>Lines for the log after "Stop, then try an event".</summary>
public sealed record StopObservation(BugseeStatus Status, bool EventResult, bool SetAttributeResult, bool ClearAttributeResult);

public static class StopDemo
{
    public static IReadOnlyList<string> Describe(StopObservation observed) => throw new NotImplementedException();
}

/// <summary>Log text for the feedback listeners.</summary>
public static class FeedbackEventFormatter
{
    public static string NewMessages(string[]? messages) => throw new NotImplementedException();

    public static string MessageSent(string? message) => throw new NotImplementedException();
}
