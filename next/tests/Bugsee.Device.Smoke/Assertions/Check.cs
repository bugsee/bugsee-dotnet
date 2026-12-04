using System.Collections.Generic;
using System.Linq;

namespace BugseePlugin.Device.Smoke.Assertions;

/// <summary>One named assertion: what was checked, whether it held, and the evidence either way.</summary>
public sealed record Check(string Name, bool Passed, string Detail)
{
    public static Check Of(string name, bool passed, string detail) => new Check(name, passed, detail);
}

public static class CheckExtensions
{
    public static IReadOnlyList<Check> Failed(this IEnumerable<Check> checks) => checks.Where(c => !c.Passed).ToList();

    public static string Describe(this IEnumerable<Check> checks) =>
        string.Join("\n", checks.Select(c => (c.Passed ? "PASS " : "FAIL ") + c.Name + ": " + c.Detail));
}
