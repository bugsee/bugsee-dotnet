using System;
using System.Collections.Generic;
using System.Reflection;

namespace BugseePlugin.ApiSurface.Tests.Rules;

internal sealed record Violation(string Rule, string Where);

/// <summary>
/// STUB (red commit): the reflection rules of docs/facade/design-rules.md section "Guards" find nothing yet.
/// </summary>
internal static class DesignRules
{
    /// <summary>The old synchronous names that keep returning Task without the Async suffix (design rule 5).</summary>
    public static readonly IReadOnlySet<string> LegacyAsyncNames = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Static members of Bugsee that have no instance counterpart on IBugsee.</summary>
    public static readonly IReadOnlySet<string> StaticOnly = new HashSet<string>(StringComparer.Ordinal);

    public static IReadOnlyList<Violation> Nullability(Assembly assembly, Func<Type, bool> include) => Array.Empty<Violation>();

    public static IReadOnlyList<Violation> AsyncNaming(Assembly assembly, Func<Type, bool> include) => Array.Empty<Violation>();

    public static IReadOnlyList<Violation> ObsoleteMessages(Assembly assembly, Func<Type, bool> include) => Array.Empty<Violation>();

    public static IReadOnlyList<Violation> Mirror(Type staticType, Type interfaceType) => Array.Empty<Violation>();

    public static IReadOnlyDictionary<string, IReadOnlyCollection<string>> Surface(Assembly assembly, Func<Type, bool> include) =>
        new Dictionary<string, IReadOnlyCollection<string>>();

    public static IReadOnlyList<Violation> Parity(
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> left, string leftName,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> right, string rightName) => Array.Empty<Violation>();
}
