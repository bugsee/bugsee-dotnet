using System.IO;
using Xunit;

namespace BugseePlugin.Tests.Facade.Data;

/// <summary>Pins the p3-data.md claims that phase (b) copies from: shipped iOS selectors/shapes and the meaning of the data bools.</summary>
public class NativeMappingDocTests
{
    private static readonly string Doc =
        File.ReadAllText(Path.Combine(RepoPaths.NextRoot, "docs", "facade", "p3-data.md"));

    private static string Row(string key)
    {
        foreach (var line in Doc.Split('\n'))
        {
            if (line.StartsWith("| " + key)) return line;
        }
        throw new System.InvalidOperationException("row not found: " + key);
    }

    [Fact]
    public void Ios_description_selector_is_setSpanDescription()
    {
        var row = Row("`SetName/SetDescription/SetAttribute/SetStatus`");
        Assert.Contains("setSpanDescription:", row);
        Assert.DoesNotContain("setName:/setDescription:", row);
    }

    [Fact]
    public void Ios_spans_are_documented_as_protocols_not_classes()
    {
        Assert.DoesNotContain("-[BGSSpan", Doc);
        Assert.DoesNotContain("(`Span` / `BGSSpan`)", Doc);
        Assert.Contains("`@protocol BGSSpan`", Doc);
        Assert.Contains("`BGSTransaction`", Doc);
        Assert.Contains("[Protocol]", Doc);
        Assert.Contains("`id<BGSSpan>`", Doc);
    }

    [Fact]
    public void Event_does_not_claim_a_native_answer()
    {
        Assert.DoesNotContain("returns native's answer", Doc);
    }

    [Fact]
    public void Void_native_data_calls_are_documented_with_the_true_after_no_throw_rule()
    {
        Assert.Contains("no native answer", Doc);
        Assert.Contains("validated and handed to the SDK without throwing", Doc);
        Assert.Contains("seam implementations return `true` after a non-throwing call", Doc);
    }

    [Fact]
    public void Seam_contract_states_the_void_native_rule()
    {
        var src = File.ReadAllText(Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Internal", "Facade", "Data", "INativeData.cs"));
        Assert.Contains("native returns void", src);
        Assert.Contains("return true after a non-throwing call", src);
    }
}
