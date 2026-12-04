using System.IO;
using System.Linq;
using BugseePlugin.ApiSurface.Tests.Rules;
using Xunit;

namespace BugseePlugin.ApiSurface.Tests;

/// <summary>
/// The design rules are only useful if the modules can find them, and only true if they say what the guards enforce.
/// So the document is checked against the guard code (legacy async names, static-only members, rule ids) and the README
/// decisions table must point at it.
/// </summary>
public class DocsTests
{
    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { ShippedPackages.NextRoot }.Concat(parts).ToArray()));

    [Theory]
    [InlineData("## Namespaces")]
    [InlineData("## Entry points")]
    [InlineData("## Never throw: the guard")]
    [InlineData("## Plain net8.0")]
    [InlineData("## Seams")]
    [InlineData("## Shared types")]
    [InlineData("## Public API files")]
    [InlineData("## Guards")]
    [InlineData("## Consumer compile")]
    [InlineData("## Projects and the solution")]
    [InlineData("## Notes for the bindings module")]
    public void TheDesignRulesDocumentHasTheSection(string heading)
    {
        Assert.Contains(heading, Read("docs", "facade", "design-rules.md"));
    }

    [Fact]
    public void TheDocumentNamesEveryLegacyAsyncNameAndStaticOnlyMember()
    {
        var doc = Read("docs", "facade", "design-rules.md");
        foreach (var name in DesignRules.LegacyAsyncNames.Concat(DesignRules.StaticOnly))
        {
            Assert.Contains("`" + name + "`", doc);
        }
    }

    [Theory]
    [InlineData("S1")]
    [InlineData("S2")]
    [InlineData("S3")]
    [InlineData("S4")]
    [InlineData("S5")]
    [InlineData("posts-ok")]
    [InlineData("Probe.<Area>.cs")]
    [InlineData("FacadeRuntime.<Area>.cs")]
    [InlineData("INativeCore")]
    public void TheDocumentExplainsTheGuardVocabulary(string term)
    {
        Assert.Contains(term, Read("docs", "facade", "design-rules.md"));
    }

    [Fact]
    public void TheReadmeDecisionsTablePointsAtTheFacadeRules()
    {
        var readme = Read("README.md");
        Assert.Contains("| Public namespace |", readme);
        Assert.Contains("| Public API gate |", readme);
        Assert.Contains("docs/facade/design-rules.md", readme);
        Assert.Contains("tests/Bugsee.Consumer.Compile", readme);
    }
}
