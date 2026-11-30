using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BugseePlugin.Bindings.iOS.Tests;

/// <summary>
/// A [Protocol] interface without [Model] generates BOTH an I-prefixed interface and a class of the same name whose [Abstract]
/// members all throw You_Should_Not_Call_base_In_This_Method. The SDK's objects are only wrapped in the working proxy
/// (BGSSpanWrapper, ...) when the declared type is the INTERFACE (IBGSSpan), so a parameter or return typed as the class
/// hands the caller the throwing class. Source and selector tests cannot see that: this one checks the C# types.
/// </summary>
public class ProtocolTypeUsageTests
{
    /// <summary>Pre-existing, outside P1's span/breadcrumb scope, and listed so it cannot grow: each still hands out the
    /// throwing class (reported in the P1 hand-off as known-broken). A type leaves this list by being retyped.</summary>
    private static readonly HashSet<string> KnownBrokenPreExisting = new() { "BGSWrapperChannel", "BGSReportContract", "BGSAttachmentContract" };

    internal static string Source() => ApiModel.StripComments(Paths.ReadBinding("ApiDefinition.cs"));

    /// <summary>[Protocol] interfaces that are not [Model] (a [Model] one is subclassed by managed code, so its class is the point).</summary>
    internal static HashSet<string> ProtocolClassNames() =>
        Regex.Matches(Source(), @"(?<attrs>(?:\[[^\]]*\]\s*)+)interface\s+(?<name>\w+)")
            .Where(m => Regex.IsMatch(m.Groups["attrs"].Value, @"\[Protocol") && !Regex.IsMatch(m.Groups["attrs"].Value, @"\bModel\b"))
            .Select(m => m.Groups["name"].Value).ToHashSet();

    /// <summary>The source with attributes and interface headers removed: what is left is signatures.</summary>
    private static string Signatures()
    {
        var text = Regex.Replace(Source(), @"\[[^\]]*\]", " ");
        return Regex.Replace(text, @"interface\s+\w+\s*(:\s*[\w,\s]+)?\{", "{");
    }

    [Fact]
    public void ThereAreProtocolInterfacesToCheck()
    {
        var names = ProtocolClassNames();
        Assert.Contains("BGSSpan", names);
        Assert.Contains("BGSTransaction", names);
        Assert.Contains("BGSBreadcrumb", names);
        Assert.Contains("BGSBugseeExchangeFactory", names);
    }

    [Fact]
    public void NoProtocolClassIsUsedAsAParameterOrReturnType()
    {
        var sigs = Signatures();
        var offenders = new List<string>();
        foreach (var name in ProtocolClassNames().Except(KnownBrokenPreExisting))
        {
            foreach (Match m in Regex.Matches(sigs, @"(?<![\w.])" + name + @"(?!\w)"))
            {
                var start = sigs.LastIndexOfAny(new[] { ';', '{', '}' }, m.Index) + 1;
                var end = sigs.IndexOfAny(new[] { ';', '{' }, m.Index);
                offenders.Add(name + " in: " + Regex.Replace(sigs[start..(end < 0 ? sigs.Length : end)], @"\s+", " ").Trim());
            }
        }
        Assert.True(offenders.Count == 0, "protocol CLASS used where the I-interface is required (use I" + "<name>):\n" + string.Join("\n", offenders));
    }

    [Fact]
    public void TheKnownBrokenListHasNoStaleEntries()
    {
        var sigs = Signatures();
        foreach (var name in KnownBrokenPreExisting)
        {
            Assert.True(Regex.IsMatch(sigs, @"(?<![\w.])" + name + @"(?!\w)"), name + " is no longer used as a class: remove it from KnownBrokenPreExisting");
        }
    }

    /// <summary>bgen emits the I-interface itself, but the definitions file must still compile, so every used
    /// I&lt;Protocol&gt; needs a forward declaration (<c>interface IBGSSpan {}</c>) in ApiDefinition.cs. Text tests passed
    /// while the binding did not compile (CS0246), so this checks declared-vs-used.</summary>
    [Fact]
    public void EveryUsedProtocolInterfaceIsForwardDeclared()
    {
        var protocols = ProtocolClassNames();
        var used = Regex.Matches(Source(), @"(?<![\w.])I(?<n>\w+)(?!\w)").Select(m => m.Groups["n"].Value).Where(protocols.Contains).ToHashSet();
        Assert.NotEmpty(used);
        var missing = used.Where(n => !Regex.IsMatch(Source(), @"\binterface\s+I" + n + @"\s*\{")).Select(n => "I" + n).ToList();
        Assert.True(missing.Count == 0, "used but not forward-declared in ApiDefinition.cs (CS0246 in bgen): " + string.Join(", ", missing));
    }
}
