using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace BugseePlugin.Bindings.Android.Tests;

/// <summary>
/// What is bound is exactly what docs/binding-surface.md lists. The bound surface is read from the generator's trimmed
/// api.xml.fixed, which is what the C# is generated from, not re-derived by evaluating the XPath in the test.
/// </summary>
public class SurfaceTests
{
    private static string Doc() => File.ReadAllText(Paths.SurfaceDoc);

    private static string Section(string doc, string header)
    {
        var start = doc.IndexOf(header, StringComparison.Ordinal);
        Assert.True(start >= 0, "doc section missing: " + header);
        var next = doc.IndexOf("\n## ", start + header.Length, StringComparison.Ordinal);
        return next < 0 ? doc[start..] : doc[start..next];
    }

    private static string[] BoundTypes() =>
        XDocument.Load(Paths.ApiXmlFixed()).Root!.Elements("package")
            .SelectMany(p => p.Elements().Where(e => e.Name == "class" || e.Name == "interface")
                .Select(t => (string)p.Attribute("name")! + "." + (string)t.Attribute("name")!))
            .OrderBy(x => x, StringComparer.Ordinal).ToArray();

    [Fact]
    public void BoundTypesAreExactlyTheDocumentedTypes()
    {
        var documented = Regex.Matches(Section(Doc(), "## Bound types"), @"^\| `(com\.[A-Za-z0-9_.]+)` \|", RegexOptions.Multiline)
            .Select(m => m.Groups[1].Value).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Assert.NotEmpty(documented);
        Assert.Equal(documented, BoundTypes());
    }

    private static string[] ReasonRows(string doc) =>
        Regex.Matches(Section(doc, "## Bound types"), @"^\| `com\.[A-Za-z0-9_.]+` \| (.+) \|\r?$", RegexOptions.Multiline)
            .Select(m => m.Groups[1].Value).ToArray();

    [Fact]
    public void ReasonRowsAreFoundInADocWithCrlfLineEndings()
    {
        var lf = "## Bound types\n\n| Type | Why |\n|---|---|\n| `com.a.B` | a reason that is long enough |\n";
        Assert.Equal(ReasonRows(lf), ReasonRows(lf.Replace("\n", "\r\n")));
        Assert.Single(ReasonRows(lf.Replace("\n", "\r\n")));
    }

    [Fact]
    public void EveryDocumentedTypeHasAOneLineReason()
    {
        var rows = ReasonRows(Doc());
        Assert.NotEmpty(rows);
        Assert.All(rows, reason => Assert.True(reason.Trim().Length > 15, "reason too short: " + reason));
    }

    [Fact]
    public void BoundBugseeMembersAreExactlyTheDocumentedMembers()
    {
        var section = Section(Doc(), "## Bound members of `Bugsee`");
        var list = section[..section.IndexOf("Why these", StringComparison.Ordinal)];
        var documented = Regex.Matches(list, "`([A-Za-z]+)`").Select(m => m.Groups[1].Value)
            .Where(n => n != "Bugsee").Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var bugsee = XDocument.Load(Paths.ApiXmlFixed()).Root!.Elements("package")
            .Single(p => (string)p.Attribute("name")! == "com.bugsee.library").Elements("class")
            .Single(c => (string)c.Attribute("name")! == "Bugsee");
        var bound = bugsee.Elements("method").Select(m => (string)m.Attribute("name")!).Distinct()
            .OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Assert.Equal(documented, bound);
        Assert.Empty(bugsee.Elements("constructor"));
    }

    [Fact]
    public void DeprecatedAndContextlessOverloadsAreNotBound()
    {
        var bugsee = XDocument.Load(Paths.ApiXmlFixed()).Root!.Elements("package")
            .Single(p => (string)p.Attribute("name")! == "com.bugsee.library").Elements("class")
            .Single(c => (string)c.Attribute("name")! == "Bugsee");
        var logException = bugsee.Elements("method").Where(m => (string)m.Attribute("name")! == "logException").ToArray();
        Assert.Equal(2, logException.Length);
        Assert.DoesNotContain(logException, m => m.Elements("parameter").Any(p => (string)p.Attribute("type")! == "java.util.Map"));
        Assert.DoesNotContain(bugsee.Elements("method").Where(m => (string)m.Attribute("name")! == "launch"),
            m => m.Elements("parameter").Count() == 1);
    }

    [Fact]
    public void MetadataRemovesEverythingByDefault()
    {
        var text = File.ReadAllText(Path.Combine(Paths.BindingDir, "Transforms", "Metadata.xml"));
        // a remove-node over every package that is not on the allow-list; nothing is "include"d by omission
        Assert.Matches(@"<remove-node path=""/api/package\[not\(@name='", text);
        // and every kept package has its own type allow-list
        foreach (var p in XDocument.Load(Paths.ApiXmlFixed()).Root!.Elements("package"))
        {
            var name = (string)p.Attribute("name")!;
            Assert.Contains($"/api/package[@name='{name}']/*[not(", text);
        }
    }

    [Fact]
    public void BoundConstantsComeFromTheSdkNotFromUs()
    {
        var root = XDocument.Load(Paths.ApiXmlFixed()).Root!;
        XElement Type(string package, string name) => root.Elements("package").Single(p => (string)p.Attribute("name")! == package)
            .Elements().Single(t => (string)t.Attribute("name")! == name);
        var options = Type("com.bugsee.library.contracts.options", "Options").Elements("field").ToArray();
        Assert.NotEmpty(options);
        Assert.All(options, f => Assert.StartsWith("com.bugsee.option.", ((string)f.Attribute("value")!).Trim('"'), StringComparison.Ordinal));
        var ndk = Type("com.bugsee.library.contracts.options", "NdkOptions").Elements("field")
            .ToDictionary(f => (string)f.Attribute("name")!, f => ((string)f.Attribute("value")!).Trim('"'));
        Assert.Equal("com.bugsee.option.capture.crash-signals", ndk["CrashSignals"]);
    }

    /// <summary>Android 7.7.0 adds ReportOptions (domain, skipFrames, videoIncluded) and deprecates ExceptionOptions, which gets no new keys.
    /// The binding carries the current type and not the deprecated alias, with values extracted from the SDK.</summary>
    [Fact]
    public void ReportOptionsIsBoundAndTheDeprecatedExceptionOptionsIsNot()
    {
        var root = XDocument.Load(Paths.ApiXmlFixed()).Root!;
        var types = BoundTypes();
        Assert.Contains("com.bugsee.library.contracts.options.ReportOptions", types);
        Assert.DoesNotContain("com.bugsee.library.contracts.reporting.ExceptionOptions", types);
        var keys = root.Elements("package").Single(p => (string)p.Attribute("name")! == "com.bugsee.library.contracts.options")
            .Elements().Single(t => (string)t.Attribute("name")! == "ReportOptions").Elements("field")
            .ToDictionary(f => (string)f.Attribute("name")!, f => ((string)f.Attribute("value")!).Trim('"'));
        Assert.Equal("domain", keys["Domain"]);
        Assert.Equal("skipFrames", keys["SkipFrames"]);
        Assert.Equal("videoIncluded", keys["VideoIncluded"]);
    }

    [Fact]
    public void LifecyclePrefixIsOneSharedPrefixThatTheAdapterDerivesFromTheSdk()
    {
        var events = XDocument.Load(Paths.ApiXmlFixed()).Root!.Elements("package")
            .Single(p => (string)p.Attribute("name")! == "com.bugsee.library.contracts.lifecycle").Elements("interface")
            .Single(i => (string)i.Attribute("name")! == "LifecycleEvents").Elements("field")
            .Select(f => ((string)f.Attribute("value")!).Trim('"')).ToArray();
        Assert.Equal(16, events.Length); // the sync report counts 16 constants at 7.7.0
        var prefix = LifecycleEventPrefix();
        Assert.All(events, e => Assert.StartsWith(prefix, e, StringComparison.Ordinal));
        // the adapter does not carry its own copy
        var adapter = File.ReadAllText(Path.Combine(Paths.JavaDir, "com", "bugsee", "dotnet", "wrapper", "DotNetWrapper.java"));
        Assert.DoesNotContain(prefix, adapter, StringComparison.Ordinal);
        Assert.Contains("derivePrefix(LifecycleEvents.", adapter);
    }

    /// <summary>The longest common prefix of the SDK's event names, cut after the last dot.</summary>
    internal static string LifecycleEventPrefix()
    {
        var events = XDocument.Load(Paths.ApiXmlFixed()).Root!.Elements("package")
            .Single(p => (string)p.Attribute("name")! == "com.bugsee.library.contracts.lifecycle").Elements("interface")
            .Single(i => (string)i.Attribute("name")! == "LifecycleEvents").Elements("field")
            .Select(f => ((string)f.Attribute("value")!).Trim('"')).ToArray();
        var prefix = events[0];
        foreach (var e in events)
        {
            while (!e.StartsWith(prefix, StringComparison.Ordinal)) prefix = prefix[..^1];
        }
        return prefix[..(prefix.LastIndexOf('.') + 1)];
    }

    internal static string ViewHierarchyRequestType() =>
        ClassFile.StringConstant(
            BuildProducts.NestedZipEntryBytes(BuildProducts.CoreAar(), "classes.jar", "com/bugsee/library/contracts/internal/DataRequestTypes.class"),
            "VIEW_HIERARCHY");

    /// <summary>The SDK's bounded early-crash-recovery thread name, confirmed present in the pinned core classes.jar.</summary>
    internal static string BoundedReportHandlerThreadName()
    {
        const string name = "bugsee-report-handler-bounded";
        var bytes = BuildProducts.NestedZipEntryBytes(BuildProducts.CoreAar(), "classes.jar", "com/bugsee/library/reporting/BugseeIssueReportingCoordinator.class");
        Assert.Contains(name, System.Text.Encoding.UTF8.GetString(bytes));
        return name;
    }

    [Fact]
    public void AdapterBoundedThreadNameIsTheOneTheSdkUses()
    {
        Assert.Contains("\"" + BoundedReportHandlerThreadName() + "\"",
            File.ReadAllText(Path.Combine(Paths.JavaDir, "com", "bugsee", "dotnet", "wrapper", "DotNetWrapper.java")));
    }
}
