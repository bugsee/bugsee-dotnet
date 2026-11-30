using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace BugseePlugin.Bindings.Android.Tests;

/// <summary>
/// P1 (facade plan section 2): the members the customer-facing facade forwards to that the wrapper-only binding left out.
/// Read from the generator's trimmed api.xml.fixed, which is what the C# is generated from.
/// </summary>
public class FacadeAdditionsTests
{
    private static XElement Package(string name) => XDocument.Load(Paths.ApiXmlFixed()).Root!.Elements("package")
        .Single(p => (string)p.Attribute("name")! == name);

    internal static XElement Bugsee() => Package("com.bugsee.library").Elements("class").Single(c => (string)c.Attribute("name")! == "Bugsee");

    internal static XElement? TypeOrNull(string package, string name) => XDocument.Load(Paths.ApiXmlFixed()).Root!.Elements("package")
        .SingleOrDefault(p => (string)p.Attribute("name")! == package)?.Elements()
        .SingleOrDefault(t => (t.Name == "class" || t.Name == "interface") && (string)t.Attribute("name")! == name);

    internal static string[] Arities(XElement type, string method) =>
        type.Elements("method").Where(m => (string)m.Attribute("name")! == method)
            .Select(m => string.Join(",", m.Elements("parameter").Select(p => (string)p.Attribute("type")!)))
            .OrderBy(x => x, StringComparer.Ordinal).ToArray();

    // ---- group 1: event / trace / notify / launch options (P3 C1, C2, C5; P2 A8)

    [Fact]
    public void EventIsBoundInBothForms()
    {
        Assert.Equal(new[] { "java.lang.String", "java.lang.String,java.util.HashMap<java.lang.String, java.lang.Object>" },
            Arities(Bugsee(), "event"));
    }

    [Fact]
    public void TraceIsBound()
    {
        Assert.Equal(new[] { "java.lang.String,java.lang.Object" }, Arities(Bugsee(), "trace"));
    }

    [Fact]
    public void NotifyIsBoundInAllFiveForms()
    {
        var counts = Bugsee().Elements("method").Where(m => (string)m.Attribute("name")! == "notify")
            .Select(m => m.Elements("parameter").Count()).OrderBy(x => x).ToArray();
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, counts);
        var urgent = Bugsee().Elements("method").Single(m => (string)m.Attribute("name")! == "notify" && m.Elements("parameter").Count() == 5);
        Assert.Equal("boolean", (string)urgent.Elements("parameter").Last().Attribute("type")!);
    }

    [Fact]
    public void GetLaunchOptionsIsBoundAndTheContainerIsReadable()
    {
        Assert.Single(Arities(Bugsee(), "getLaunchOptions"));
        var container = TypeOrNull("com.bugsee.library.contracts.options", "OptionsContainer");
        Assert.NotNull(container);
        var methods = container!.Elements("method").Select(m => (string)m.Attribute("name")!).ToHashSet();
        Assert.Contains("toMap", methods);
        Assert.Contains("hasOption", methods);
        // the serialisation parents stay unbound (see the metadata rule for SDK-internal marker interfaces)
        Assert.DoesNotContain(container.Elements("implements"), i => ((string)i.Attribute("name")!).Contains(".shared.serialization."));
    }

    [Fact]
    public void TheFacadeAdditionsAreDocumentedWithAReason()
    {
        var doc = File.ReadAllText(Paths.SurfaceDoc);
        foreach (var member in new[] { "`event`", "`trace`", "`notify`", "`getLaunchOptions`" })
        {
            Assert.Contains(member, doc[doc.IndexOf("## Bound members of `Bugsee`", StringComparison.Ordinal)..]);
        }
        Assert.Contains("com.bugsee.library.contracts.options.OptionsContainer", doc);
    }

    // ---- group 1: the managed-exception carrier (P5 F1)

    private static string CarrierSource() =>
        File.ReadAllText(Path.Combine(Paths.JavaDir, "com", "bugsee", "library", "DotnetManagedException.java"));

    [Fact]
    public void TheCarrierIsAThrowableKeepingTheOldSdksNameAndPackage()
    {
        var src = CarrierSource();
        Assert.Contains("package com.bugsee.library;", src);
        Assert.Matches(@"public final class DotnetManagedException extends (Throwable|Exception|RuntimeException)\b", src);
        Assert.Matches(@"public DotnetManagedException\(String reason\)", src);
    }

    [Fact]
    public void TheCarrierIsBoundWithItsStringConstructor()
    {
        var type = TypeOrNull("com.bugsee.library", "DotnetManagedException");
        Assert.NotNull(type);
        var ctor = Assert.Single(type!.Elements("constructor"));
        Assert.Equal(new[] { "java.lang.String" }, ctor.Elements("parameter").Select(p => (string)p.Attribute("type")!).ToArray());
        Assert.Contains((string)type.Attribute("extends")!, new[] { "java.lang.Throwable", "java.lang.Exception", "java.lang.RuntimeException" });
        Assert.True(BuildProducts.NestedZipHasEntry(BuildProducts.WrapperAar(), "classes.jar", "com/bugsee/library/DotnetManagedException.class"));
    }

    [Fact]
    public void TheCarrierNeverLogsOrFormatsTheReason()
    {
        var src = CarrierSource();
        Assert.DoesNotMatch(@"\bLog\.|System\.(out|err)|printStackTrace|getMessage|toString\s*\(", src);
    }

    [Fact]
    public void TheCarrierIsDocumented()
    {
        Assert.Contains("com.bugsee.library.DotnetManagedException", File.ReadAllText(Paths.SurfaceDoc));
    }
}
