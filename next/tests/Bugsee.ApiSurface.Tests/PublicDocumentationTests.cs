using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using Xunit;

namespace BugseePlugin.ApiSurface.Tests;

/// <summary>
/// Design rule (docs/facade/design-rules.md, "Documentation"): every public type and member has XML documentation, because
/// that text is the contract (including the "Without a native SDK" line). The build suppresses CS1591 for the
/// internal-heavy library, so this test is the gate; it also catches generated public types nobody meant to ship
/// (for example the Android resource designer, a public class named Resource in the library's root namespace).
/// </summary>
public class PublicDocumentationTests
{
    [Fact]
    public void ADelegateTypeIsDocumentedByItsTypeEntryAloneItsCompilerGeneratedMembersAreNotRequired()
    {
        using var asm = new ShippedAssembly("net8.0", typeof(PublicDocumentationTests).Assembly.Location);
        var keys = new[] { "T:BugseePlugin.ApiSurface.Tests.Fixtures.GoodDelegate" };
        var missing = PublicDocumentation.Missing(asm.Assembly, keys)
            .Where(m => m.Contains("GoodDelegate", StringComparison.Ordinal))
            .ToList();
        Assert.Empty(missing);
    }

    [Theory]
    [MemberData(nameof(PublicSurfaceTests.PackageTfms), MemberType = typeof(PublicSurfaceTests))]
    public void EveryPublicTypeAndMemberIsDocumented(string package, string tfm)
    {
        var p = ShippedPackages.Get(package);
        var xmlPath = Path.ChangeExtension(p.DllPath(tfm), ".xml");
        Assert.True(File.Exists(xmlPath), "documentation file not generated: " + xmlPath);
        var keys = XDocument.Load(xmlPath).Descendants("member")
            .Select(m => (string?)m.Attribute("name") ?? string.Empty)
            .ToList();

        using var asm = p.Open(tfm);
        var missing = PublicDocumentation.Missing(asm.Assembly, keys);

        Assert.True(missing.Count == 0,
            $"{package} ({tfm}): public API without XML documentation (a generated type that should not ship is a leak, not a doc gap):\n  "
            + string.Join("\n  ", missing.OrderBy(x => x, StringComparer.Ordinal).Take(40)));
    }
}

/// <summary>The documentation gate, over any assembly and a set of documentation-file member keys.</summary>
internal static class PublicDocumentation
{
    public static System.Collections.Generic.List<string> Missing(Assembly assembly, System.Collections.Generic.IReadOnlyCollection<string> keys)
    {
        var missing = new System.Collections.Generic.List<string>();
        foreach (var type in assembly.GetExportedTypes())
        {
            var typeName = type.FullName!.Replace('+', '.');
            if (!keys.Contains("T:" + typeName))
            {
                missing.Add("T:" + typeName);
            }

            if (type.BaseType?.FullName == "System.MulticastDelegate")
            {
                // The compiler generates the members of a delegate; the T: entry (with its param and returns tags) is its contract.
                continue;
            }

            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            foreach (var m in type.GetMembers(flags))
            {
                var (kind, name) = m switch
                {
                    ConstructorInfo => ("M", "#ctor"),
                    MethodInfo mi when mi.IsSpecialName => ("", string.Empty),
                    MethodInfo mi => ("M", mi.Name),
                    PropertyInfo pi => ("P", pi.Name),
                    FieldInfo fi when fi.IsSpecialName => ("", string.Empty),
                    FieldInfo fi => ("F", fi.Name),
                    EventInfo ei => ("E", ei.Name),
                    _ => ("", string.Empty),
                };
                if (kind.Length == 0)
                {
                    continue;
                }
                var prefix = kind + ":" + typeName + "." + name;
                if (!keys.Any(k => k == prefix || k.StartsWith(prefix + "(", StringComparison.Ordinal)))
                {
                    missing.Add(prefix);
                }
            }
        }

        return missing;
    }
}
