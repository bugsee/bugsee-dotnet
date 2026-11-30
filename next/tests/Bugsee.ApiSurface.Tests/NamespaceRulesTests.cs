using System;
using System.Linq;
using Xunit;

namespace BugseePlugin.ApiSurface.Tests;

/// <summary>
/// Facade plan 1.2 / 3.1. Any namespace named "Bugsee" in a referenced assembly, even one that holds only internal
/// types, wins C# name lookup over the customer's "using BugseePlugin; Bugsee.Launch(...)" and breaks it with CS0234.
/// So no type in any assembly the Bugsee package ships (library or bindings, any TFM) may sit in a namespace whose
/// first segment is "Bugsee".
/// </summary>
public class NamespaceRulesTests
{
    public static TheoryData<string> Tfms() => new(ShippedPackages.Library.Tfms);

    [Theory]
    [MemberData(nameof(Tfms))]
    public void NoTypeSitsUnderATopLevelBugseeNamespace(string tfm)
    {
        var offenders = ShippedPackages.Library.OpenWithBindings(tfm)
            .SelectMany(a => a.Assembly.GetTypes().Select(t => (Assembly: a.Name, Type: t)))
            .Where(x => x.Type.Namespace is { } ns && (ns == "Bugsee" || ns.StartsWith("Bugsee.", StringComparison.Ordinal)))
            .Select(x => $"{x.Assembly}: {x.Type.Namespace}")
            .Distinct()
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToList();

        Assert.True(offenders.Count == 0,
            "namespaces that shadow the customer-facing type 'Bugsee' (CS0234 for 'using BugseePlugin; Bugsee.Launch(...)'):\n  "
            + string.Join("\n  ", offenders));
    }
}
