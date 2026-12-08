using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Bugsee.Build.Edit;
using Bugsee.Build.Safety;
using Xunit;

namespace Bugsee.Build.Tests;

/// <summary>The exact ordered line-survival oracle (workbook 17.8): not "contains".</summary>
internal static class EditOracle
{
    private static readonly Regex Split = new(@"\r\n|\n|\r", RegexOptions.Compiled);

    public static List<(string Text, string Term)> Lines(string s)
    {
        var list = new List<(string, string)>();
        var pos = 0;
        foreach (Match m in Split.Matches(s))
        {
            list.Add((s.Substring(pos, m.Index - pos), m.Value));
            pos = m.Index + m.Length;
        }
        if (pos < s.Length) list.Add((s.Substring(pos), ""));
        return list;
    }

    public static string[] BlockShape(bool hasKinds) =>
        hasKinds
            ? new[] { SymbolsRecipe.Begin, "<PropertyGroup>", "<BugseeUploadSymbols>*</BugseeUploadSymbols>", "<BugseeSymbolKinds>*</BugseeSymbolKinds>", "</PropertyGroup>", SymbolsRecipe.End }
            : new[] { SymbolsRecipe.Begin, "<PropertyGroup>", "<BugseeUploadSymbols>*</BugseeUploadSymbols>", "</PropertyGroup>", SymbolsRecipe.End };

    private static bool ShapeMatches(string trimmed, string shape) =>
        shape.Contains('*') ? Regex.IsMatch(trimmed, "^" + Regex.Escape(shape).Replace("\\*", "(true|false|[a-z;]+)") + "$") : trimmed == shape;

    /// <summary>output == input with ONE contiguous run of our block lines inserted: every input line survives byte for byte and in order.</summary>
    public static bool IsPureInsertion(string input, string output, bool hasKinds)
    {
        var a = Lines(input);
        var b = Lines(output);
        var shape = BlockShape(hasKinds);
        if (b.Count != a.Count + shape.Length) return false;
        for (var k = 0; k <= a.Count; k++)
        {
            var ok = true;
            for (var i = 0; i < k && ok; i++) ok = a[i] == b[i];
            for (var i = 0; i < shape.Length && ok; i++) ok = ShapeMatches(b[k + i].Text.Trim(), shape[i]);
            for (var i = k; i < a.Count && ok; i++) ok = a[i] == b[i + shape.Length];
            if (ok) return true;
        }
        return false;
    }
}

public class SymbolsRecipeTests
{
    private static readonly SymbolsOptions On = new(true, null);

    private const string Template =
        "<Project Sdk=\"Microsoft.NET.Sdk\">\n" +
        "\n" +
        "  <PropertyGroup>\n" +
        "    <TargetFramework>net8.0</TargetFramework>\n" +
        "  </PropertyGroup>\n" +
        "\n" +
        "</Project>\n";

    [Fact]
    public void Apply_inserts_one_marked_block_before_the_closer_and_nothing_else_changes()
    {
        var r = SymbolsRecipe.Apply(Template, On);

        Assert.Equal(EditStatus.Applied, r.Status);
        Assert.Equal(
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n\n  <PropertyGroup>\n    <TargetFramework>net8.0</TargetFramework>\n  </PropertyGroup>\n\n" +
            "  <!-- bugsee:begin symbols v1 -->\n  <PropertyGroup>\n    <BugseeUploadSymbols>true</BugseeUploadSymbols>\n  </PropertyGroup>\n  <!-- bugsee:end symbols -->\n" +
            "</Project>\n", r.Text);
        Assert.True(EditOracle.IsPureInsertion(Template, r.Text, false));
    }

    [Fact]
    public void A_second_apply_changes_nothing_and_the_round_trip_is_byte_for_byte()
    {
        var once = SymbolsRecipe.Apply(Template, On);
        var twice = SymbolsRecipe.Apply(once.Text, On);
        Assert.Equal(EditStatus.Unchanged, twice.Status);
        Assert.Equal(once.Text, twice.Text);

        var removed = SymbolsRecipe.Remove(once.Text);
        Assert.Equal(EditStatus.Removed, removed.Status);
        Assert.Equal(Template, removed.Text);
        Assert.Equal(EditStatus.Unchanged, SymbolsRecipe.Remove(removed.Text).Status);
    }

    [Fact]
    public void Changed_options_rewrite_the_block_in_place_and_removal_still_restores_the_original()
    {
        var a = SymbolsRecipe.Apply(Template, On);
        var b = SymbolsRecipe.Apply(a.Text, new SymbolsOptions(true, "pdb;mapping"));
        Assert.Equal(EditStatus.Updated, b.Status);
        Assert.Contains("<BugseeSymbolKinds>pdb;mapping</BugseeSymbolKinds>", b.Text, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(b.Text, "bugsee:begin"));
        Assert.True(EditOracle.IsPureInsertion(Template, b.Text, true));
        var c = SymbolsRecipe.Apply(b.Text, new SymbolsOptions(false, null));
        Assert.Equal(EditStatus.Updated, c.Status);
        Assert.Equal(Template, SymbolsRecipe.Remove(c.Text).Text);
    }

    [Theory]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void Other_line_terminators_are_kept_and_reused(string nl)
    {
        var text = Template.Replace("\n", nl);
        var r = SymbolsRecipe.Apply(text, On);
        Assert.Equal(EditStatus.Applied, r.Status);
        Assert.True(EditOracle.IsPureInsertion(text, r.Text, false));
        Assert.Equal(text, SymbolsRecipe.Remove(r.Text).Text);
    }

    [Fact]
    public void Tabs_and_four_space_indentation_follow_the_file()
    {
        var tabs = "<Project>\n\t<PropertyGroup>\n\t\t<A>1</A>\n\t</PropertyGroup>\n</Project>\n";
        var r = SymbolsRecipe.Apply(tabs, On);
        Assert.Contains("\t<!-- bugsee:begin symbols v1 -->\n\t<PropertyGroup>\n\t\t<BugseeUploadSymbols>", r.Text, StringComparison.Ordinal);
        Assert.Equal(tabs, SymbolsRecipe.Remove(r.Text).Text);

        var four = "<Project>\n    <PropertyGroup>\n        <A>1</A>\n    </PropertyGroup>\n</Project>\n";
        var r4 = SymbolsRecipe.Apply(four, On);
        Assert.Contains("    <!-- bugsee:begin symbols v1 -->\n    <PropertyGroup>\n        <BugseeUploadSymbols>", r4.Text, StringComparison.Ordinal);
        Assert.Equal(four, SymbolsRecipe.Remove(r4.Text).Text);
    }

    [Fact]
    public void A_file_without_a_final_newline_round_trips()
    {
        var text = Template.TrimEnd('\n');
        var r = SymbolsRecipe.Apply(text, On);
        Assert.Equal(EditStatus.Applied, r.Status);
        Assert.False(r.Text.EndsWith('\n'));
        Assert.Equal(text, SymbolsRecipe.Remove(r.Text).Text);
    }

    [Fact]
    public void The_customers_own_property_is_never_duplicated_and_never_removed()
    {
        var own = Template.Replace("</Project>", "  <PropertyGroup><BugseeUploadSymbols>false</BugseeUploadSymbols></PropertyGroup>\n</Project>");
        var r = SymbolsRecipe.Apply(own, On);
        Assert.Equal(EditStatus.Unchanged, r.Status);
        Assert.Equal(own, r.Text);
        Assert.Equal(EditStatus.Unchanged, SymbolsRecipe.Remove(own).Status);

        // MSBuild property names are case-insensitive: a differently-cased declaration is the same property.
        var cased = Template.Replace("</Project>", "  <PropertyGroup><bugseeuploadsymbols>false</bugseeuploadsymbols></PropertyGroup>\n</Project>");
        Assert.Equal(EditStatus.Unchanged, SymbolsRecipe.Apply(cased, On).Status);
    }

    [Fact]
    public void A_customer_property_added_after_our_block_stops_the_block_from_being_rewritten()
    {
        // Our block is in; the customer then declares the property themselves. A later apply with other options must
        // leave the file alone (17.5), not rewrite our block around their declaration.
        var ours = SymbolsRecipe.Apply(Template, new SymbolsOptions(true, "pdb")).Text;
        var theirs = ours.Replace("  <PropertyGroup>\n    <TargetFramework>", "  <PropertyGroup>\n    <BugseeUploadSymbols>false</BugseeUploadSymbols>\n    <TargetFramework>");
        Assert.NotEqual(ours, theirs);

        var r = SymbolsRecipe.Apply(theirs, new SymbolsOptions(true, "pdb;dsym"));

        Assert.Equal(EditStatus.Unchanged, r.Status);
        Assert.Equal(theirs, r.Text);
        // Same options as the block already has: still nothing to do.
        Assert.Equal(EditStatus.Unchanged, SymbolsRecipe.Apply(theirs, new SymbolsOptions(true, "pdb")).Status);
        // And with no customer declaration, changed options still rewrite our block in place.
        Assert.Equal(EditStatus.Updated, SymbolsRecipe.Apply(ours, new SymbolsOptions(true, "pdb;dsym")).Status);
    }

    [Fact]
    public void A_commented_out_customer_property_is_not_a_declaration()
    {
        var text = Template.Replace("</Project>", "  <!-- <BugseeUploadSymbols>false</BugseeUploadSymbols> -->\n</Project>");
        var r = SymbolsRecipe.Apply(text, On);
        Assert.Equal(EditStatus.Applied, r.Status);
        Assert.True(EditOracle.IsPureInsertion(text, r.Text, false));
    }

    [Fact]
    public void Marker_lines_inside_a_customer_comment_are_not_ours()
    {
        // The line starts inside the customer's comment (the first line opens it), so it is theirs, not our marker.
        var text = Template.Replace("</Project>", "  <!--\n  <!-- bugsee:begin symbols v1 -->\n  -->\n</Project>");
        Assert.Equal(LineStart.Comment, XmlLineScanner.Scan(text).Lines.First(l => l.Text.Contains("bugsee:begin", StringComparison.Ordinal)).Start);
        var r = SymbolsRecipe.Apply(text, On);
        Assert.Equal(EditStatus.Applied, r.Status);
        Assert.True(EditOracle.IsPureInsertion(text, r.Text, false));
        Assert.Equal(text, SymbolsRecipe.Remove(r.Text).Text);
        Assert.Equal(EditStatus.Unchanged, SymbolsRecipe.Remove(text).Status); // their comment line is never removed
    }

    [Fact]
    public void A_hand_edited_block_is_refused_by_apply_and_by_remove()
    {
        var ours = SymbolsRecipe.Apply(Template, On).Text;
        var edited = ours.Replace("<BugseeUploadSymbols>true", "<BugseeUploadSymbols>true</BugseeUploadSymbols><Extra>x");
        edited = ours.Replace("  </PropertyGroup>\n  <!-- bugsee:end", "    <Mine>1</Mine>\n  </PropertyGroup>\n  <!-- bugsee:end");
        Assert.Equal(EditStatus.Refused, SymbolsRecipe.Apply(edited, On).Status);
        Assert.Equal(EditStatus.Refused, SymbolsRecipe.Remove(edited).Status);
        Assert.Equal(edited, SymbolsRecipe.Remove(edited).Text);
    }

    [Fact]
    public void A_wrongly_indented_block_is_refused()
    {
        var ours = SymbolsRecipe.Apply(Template, On).Text;
        var odd = ours.Replace("  </PropertyGroup>\n  <!-- bugsee:end", "   </PropertyGroup>\n  <!-- bugsee:end");
        Assert.Equal(EditStatus.Refused, SymbolsRecipe.Remove(odd).Status);
    }

    [Fact]
    public void A_stray_marker_loses_only_its_own_comment_line()
    {
        var text = Template.Replace("</Project>", "  <!-- bugsee:begin symbols v1 -->\n  <PropertyGroup><X>1</X></PropertyGroup>\n</Project>");
        Assert.Equal(EditStatus.Refused, SymbolsRecipe.Apply(text, On).Status);
        var r = SymbolsRecipe.Remove(text);
        Assert.Equal(EditStatus.Removed, r.Status);
        Assert.Equal(Template.Replace("</Project>", "  <PropertyGroup><X>1</X></PropertyGroup>\n</Project>"), r.Text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("just text, not xml")]
    [InlineData("<Foo>\n</Foo>\n")]                               // wrong root
    [InlineData("<Project>\n<A>\n</Project>\n")]                  // mismatched
    [InlineData("<Project>\n<!-- open\n</Project>\n")]            // EOF in a comment
    [InlineData("<Project>\n</Project>\n</Project>\n")]            // two closers
    [InlineData("<Project><A/></Project>\n")]                     // closer shares its line
    [InlineData("<Project>\n<A/></Project>\n")]                   // closer shares its line, other code before
    [InlineData("<Project>\n</Project><!-- c -->\n")]             // code after the closer
    [InlineData("<Project>\n</Project\n>\n")]                     // the Allman analogue: '>' on the next line
    [InlineData("<Project>\n<!-- c\n--></Project>\n")]            // the closer line begins inside a comment
    [InlineData("<!DOCTYPE Project [ <!ENTITY x \"y\"> ]>\n<Project>\n</Project>\n")]
    public void Anything_that_is_not_a_canonical_anchor_is_refused_untouched_with_a_message(string text)
    {
        var r = SymbolsRecipe.Apply(text, On);
        Assert.Equal(EditStatus.Refused, r.Status);
        Assert.Equal(text, r.Text);
        Assert.False(string.IsNullOrWhiteSpace(r.Note));
    }

    [Fact]
    public void Real_closer_after_closers_inside_comments_cdata_and_attribute_values_is_the_one_used()
    {
        var hostile =
            "<Project>\n" +
            "<!--\n</Project>\n-->\n" +
            "<A><![CDATA[\n</Project>\n]]></A>\n" +
            "<B c=\"\n</Project>\n\"/>\n" +
            "</Project>\n";
        var r = SymbolsRecipe.Apply(hostile, On);
        Assert.Equal(EditStatus.Applied, r.Status);
        Assert.True(EditOracle.IsPureInsertion(hostile, r.Text, false));
        Assert.EndsWith("  <!-- bugsee:end symbols -->\n</Project>\n", r.Text, StringComparison.Ordinal);
        Assert.Equal(hostile, SymbolsRecipe.Remove(r.Text).Text);
    }

    [Fact]
    public void Options_outside_the_closed_vocabulary_are_refused()
    {
        foreach (var kinds in new[] { "pdb;;mapping", "PDB", "pdb;pdb", "x", "pdb</BugseeSymbolKinds><X/>", "tok-secret" })
        {
            var r = SymbolsRecipe.Apply(Template, new SymbolsOptions(true, kinds));
            Assert.Equal(EditStatus.Refused, r.Status);
            Assert.DoesNotContain(kinds, r.Note, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Property_matching_is_locale_insensitive()
    {
        // Workbook 17.9: under tr_TR an ordinal-ignore-case comparison must still equate I and i.
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        Assert.Equal("ı", "I".ToLower(tr)); // precondition: this runtime really has the Turkish rules
        var old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = tr;
            var env = new DictionaryEnvironment().Set("bugsee_endpoint", "https://x.example.invalid");
            Assert.Equal("https://x.example.invalid", env.Get("BUGSEE_ENDPOINT"));
            var text = Template.Replace("</Project>", "  <PropertyGroup><BUGSEEUPLOADSYMBOLS>false</BUGSEEUPLOADSYMBOLS></PropertyGroup>\n</Project>");
            Assert.Equal(EditStatus.Unchanged, SymbolsRecipe.Apply(text, On).Status);
            Assert.Equal(EditStatus.Applied, SymbolsRecipe.Apply(Template, On).Status);
        }
        finally
        {
            CultureInfo.CurrentCulture = old;
        }
    }

    // ------------------------------------------------------------------------------------ the corpus

    private static readonly string[] Templates =
    {
        Template,
        "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Project ToolsVersion=\"15.0\" xmlns=\"http://schemas.microsoft.com/developer/msbuild/2003\">\n  <Import Project=\"a.props\" />\n  <PropertyGroup>\n    <Configuration>Debug</Configuration>\n  </PropertyGroup>\n  <ItemGroup>\n    <Compile Include=\"A.cs\" />\n  </ItemGroup>\n</Project>\n",
        "<Project>\n  <PropertyGroup>\n    <Secretish>SENTINEL_VALUE_7731</Secretish>\n  </PropertyGroup>\n</Project>\n",
        "<Project>\n</Project>\n",
    };

    // Hostile mutations applied around the anchor. Each takes a template and returns a variant.
    private static readonly (string Name, Func<string, string> Mutate)[] Hostile =
    {
        ("none", t => t),
        ("comment-opened-on-previous-line", t => t.Replace("</Project>", "<!-- SENTINEL_VALUE_7731\n</Project>")),
        ("comment-closed-on-anchor-line", t => t.Replace("</Project>", "<!--\n--></Project>")),
        ("comment-around-anchor", t => t.Replace("</Project>", "<!--\n</Project>\n-->\n</Project>")),
        ("anchor-in-cdata", t => t.Replace("</Project>", "<X><![CDATA[\n</Project>\n]]></X>\n</Project>")),
        ("anchor-in-attribute", t => t.Replace("</Project>", "<X a=\"\n</Project>\n\"/>\n</Project>")),
        ("anchor-in-pi", t => t.Replace("</Project>", "<?pi\n</Project>\n?>\n</Project>")),
        ("allman", t => t.Replace("</Project>", "</Project\n>")),
        ("shared-line", t => t.Replace("</Project>", "<Y/></Project>")),
        ("duplicate-closer", t => t + "</Project>\n"),
        ("nested-project", t => t.Replace("</Project>", "<Project>\n</Project>\n</Project>")),
        ("customers-own-property", t => t.Replace("</Project>", "<PropertyGroup><BugseeUploadSymbols>x</BugseeUploadSymbols></PropertyGroup>\n</Project>")),
        ("customers-own-block-body-edited", t => t.Replace("</Project>", "  <!-- bugsee:begin symbols v1 -->\n  <Whatever/>\n  <!-- bugsee:end symbols -->\n</Project>")),
        ("stray-end-marker", t => t.Replace("</Project>", "  <!-- bugsee:end symbols -->\n</Project>")),
        ("marker-in-comment", t => t.Replace("</Project>", "<!--\n<!-- bugsee:begin symbols v1 -->\n-->\n</Project>")),
        ("trailing-spaces-on-anchor", t => t.Replace("</Project>", "</Project>   ")),
        ("leading-spaces-on-anchor", t => t.Replace("</Project>", "      </Project>")),
        ("entity-and-unicode", t => t.Replace("</Project>", "<Z>café &amp; ☃</Z>\n</Project>")),
    };

    private static readonly (string Name, Func<string, string> Shape)[] Shapes =
    {
        ("lf", t => t),
        ("crlf", t => t.Replace("\n", "\r\n")),
        ("cr", t => t.Replace("\n", "\r")),
        ("tabs", t => t.Replace("  ", "\t")),
        ("no-final-newline", t => t.TrimEnd('\r', '\n')),
        ("mixed", t => { var i = t.IndexOf('\n'); return i < 0 ? t : t.Substring(0, i) + "\r\n" + t.Substring(i + 1); }),
    };

    public static IEnumerable<object[]> CorpusCases()
    {
        for (var ti = 0; ti < Templates.Length; ti++)
            foreach (var (hn, h) in Hostile)
                foreach (var (sn, s) in Shapes)
                    yield return new object[] { "t" + ti + "/" + hn + "/" + sn, s(h(Templates[ti])) };
    }

    [Fact]
    public void The_corpus_is_large_and_not_trivially_all_refused()
    {
        var cases = CorpusCases().Select(c => (string)c[1]).ToList();
        Assert.True(cases.Count >= 400, "corpus size " + cases.Count);
        var results = cases.Select(c => SymbolsRecipe.Apply(c, On).Status).ToList();
        Assert.True(results.Count(r => r == EditStatus.Applied) > 100);
        Assert.True(results.Count(r => r == EditStatus.Refused) > 40);
        Assert.True(results.Count(r => r == EditStatus.Unchanged) > 5);
    }

    [Theory]
    [MemberData(nameof(CorpusCases))]
    public void Every_corpus_input_is_either_accepted_with_every_line_surviving_or_refused_with_a_clean_message(string name, string input)
    {
        _ = name;
        var r = SymbolsRecipe.Apply(input, On);
        switch (r.Status)
        {
            case EditStatus.Applied:
                Assert.True(EditOracle.IsPureInsertion(input, r.Text, false), "lines lost or reordered");
                var scan = XmlLineScanner.Scan(r.Text);
                Assert.False(scan.Malformed);
                // Our lines landed in ordinary content, never inside a comment, CDATA or tag.
                int TextMarkers(XmlLineScanner x) => x.Lines.Count(l => l.Start == LineStart.Text && l.Text.Trim().StartsWith("<!-- bugsee:", StringComparison.Ordinal));
                Assert.Equal(TextMarkers(XmlLineScanner.Scan(input)) + 2, TextMarkers(scan));
                Assert.Equal(EditStatus.Unchanged, SymbolsRecipe.Apply(r.Text, On).Status);
                Assert.Equal(input, SymbolsRecipe.Remove(r.Text).Text);
                break;
            case EditStatus.Unchanged:
                Assert.Equal(input, r.Text);
                break;
            case EditStatus.Refused:
                Assert.Equal(input, r.Text);
                Assert.False(string.IsNullOrWhiteSpace(r.Note));
                Assert.DoesNotContain("SENTINEL_VALUE_7731", r.Note, StringComparison.Ordinal);
                break;
            default:
                Assert.Fail("unexpected status " + r.Status);
                break;
        }

        // Remove on any input: never loses a line that is not exactly one of our marker comments.
        var rm = SymbolsRecipe.Remove(input);
        if (rm.Status == EditStatus.Removed)
        {
            var before = EditOracle.Lines(input);
            var after = EditOracle.Lines(rm.Text);
            Assert.True(before.Count > after.Count);
            // Removed lines must be exactly our marker/body lines: the survivors are an ordered subsequence.
            var j = 0;
            foreach (var l in before)
            {
                if (j < after.Count && after[j] == l) j++;
            }
            Assert.Equal(after.Count, j);
        }
        else
        {
            Assert.Equal(input, rm.Text);
        }
    }
}
