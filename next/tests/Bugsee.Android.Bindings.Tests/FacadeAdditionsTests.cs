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

    // ---- V finding: a native network filter replaces the SDK's built-in redaction (measured on a device), so the sanitizer must be callable

    [Fact]
    public void TheDefaultNetworkSanitizerIsBoundSoAFilterCanKeepBuiltInRedaction()
    {
        Assert.Single(Arities(Bugsee(), "getDefaultNetworkSanitizer"));
        var sanitizer = TypeOrNull("com.bugsee.library.contracts.exchange", "NetworkDataSanitizer");
        Assert.NotNull(sanitizer);
        Assert.Equal(new[] { "com.bugsee.library.contracts.exchange.NetworkEvent" }, Arities(sanitizer!, "sanitize"));
        var doc = File.ReadAllText(Paths.SurfaceDoc);
        var bound = doc[doc.IndexOf("## Bound members of `Bugsee`", StringComparison.Ordinal)..doc.IndexOf("## Deliberately NOT bound", StringComparison.Ordinal)];
        Assert.Contains("`getDefaultNetworkSanitizer`", bound);
        Assert.Contains("| `com.bugsee.library.contracts.exchange.NetworkDataSanitizer` |", doc);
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

    // ---- group 2: spans, appearance, view hierarchy, native secure views (P3 J1, P6 H1/L1/K3/K4)

    private static string[] ParamTypes(XElement m) => m.Elements("parameter").Select(p => (string)p.Attribute("type")!).ToArray();

    [Fact]
    public void SpansAndTransactionsAreBoundWithTheirStatusEnum()
    {
        var bugsee = Bugsee();
        Assert.Equal(2, bugsee.Elements("method").Count(m => (string)m.Attribute("name")! == "startTransaction"));
        var span = Assert.Single(bugsee.Elements("method"), m => (string)m.Attribute("name")! == "startSpan");
        Assert.Equal(new[] { "java.lang.String", "java.lang.String" }, ParamTypes(span));
        Assert.Single(Arities(bugsee, "getActiveSpan"));

        var spanType = TypeOrNull("com.bugsee.library.contracts.performance", "Span");
        Assert.NotNull(spanType);
        var names = spanType!.Elements("method").Select(m => (string)m.Attribute("name")!).ToHashSet();
        foreach (var n in new[] { "setName", "setDescription", "setAttribute", "setStatus", "startChildSpan", "finish", "isFinished", "getStatus" })
        {
            Assert.Contains(n, names);
        }
        var transaction = TypeOrNull("com.bugsee.library.contracts.performance", "Transaction");
        Assert.NotNull(transaction);
        Assert.NotNull(TypeOrNull("com.bugsee.library.contracts.performance", "SpanStatus"));
    }

    [Fact]
    public void ThePerformanceInternalsStayUnbound()
    {
        foreach (var t in new[] { "BugseeTrace", "PerformanceDataConsumer", "PerformanceProvider", "SpanFactory", "StartupEventConsumer", "StartupEventType", "TransactionListener" })
        {
            Assert.Null(TypeOrNull("com.bugsee.library.contracts.performance", t));
        }
    }

    [Fact]
    public void AppearanceIsBoundWithTheSdksOwnReportNames()
    {
        Assert.Single(Arities(Bugsee(), "getAppearance"));
        var appearance = TypeOrNull("com.bugsee.library.contracts.appearance", "Appearance");
        Assert.NotNull(appearance);
        var names = appearance!.Elements("method").Select(m => (string)m.Attribute("name")!).ToHashSet();
        foreach (var n in new[] { "setColor", "getColor", "setString", "getString" })
        {
            Assert.Contains(n, names);
        }
        var report = TypeOrNull("com.bugsee.library.contracts.appearance", "ReportAppearance");
        Assert.NotNull(report);
        var fields = report!.Elements("field").ToDictionary(f => (string)f.Attribute("name")!, f => ((string)f.Attribute("value")!).Trim('"'));
        Assert.True(fields.Count >= 13, "the report appearance names are extracted from the SDK, not typed");
        Assert.All(fields.Values, v => Assert.StartsWith("Report::", v, StringComparison.Ordinal));
        Assert.Null(TypeOrNull("com.bugsee.library.contracts.appearance", "NotificationAppearance"));
    }

    [Fact]
    public void CaptureViewHierarchyAndTheNativeSecureViewApisAreBound()
    {
        var bugsee = Bugsee();
        Assert.Single(Arities(bugsee, "captureViewHierarchy"));
        Assert.Equal(new[] { "android.view.View" }, Arities(bugsee, "addSecureView"));
        Assert.Equal(new[] { "android.view.View" }, Arities(bugsee, "removeSecureView"));
        Assert.Equal(new[] { "android.webkit.WebView" }, Arities(bugsee, "addSecureWebView"));
        Assert.Equal(new[] { "java.lang.String" }, Arities(bugsee, "addSecureActivity"));
        Assert.Equal(new[] { "java.lang.Class<?>", "java.lang.String" }.OrderBy(x => x, StringComparer.Ordinal), Arities(bugsee, "removeSecureActivity"));
        Assert.Equal(new[] { "java.lang.Class<?>", "java.lang.String" }.OrderBy(x => x, StringComparer.Ordinal), Arities(bugsee, "isSecureActivity"));
        // the manual rectangles are served by the wrapper registry, never the public rectangle API (plan K2)
        Assert.Empty(Arities(bugsee, "addSecureRectangle"));
        Assert.Empty(Arities(bugsee, "getAllSecureRectangles"));
    }

    [Fact]
    public void TheGroupTwoAdditionsAreDocumented()
    {
        var doc = File.ReadAllText(Paths.SurfaceDoc);
        foreach (var t in new[] { "performance.Span", "performance.Transaction", "performance.SpanStatus", "appearance.Appearance", "appearance.ReportAppearance" })
        {
            Assert.Contains("com.bugsee.library.contracts." + t, doc);
        }
        var members = doc[doc.IndexOf("## Bound members of `Bugsee`", StringComparison.Ordinal)..];
        foreach (var m in new[] { "startTransaction", "startSpan", "getActiveSpan", "getAppearance", "captureViewHierarchy", "addSecureView", "removeSecureView", "addSecureWebView", "addSecureActivity", "removeSecureActivity", "isSecureActivity" })
        {
            Assert.Contains("`" + m + "`", members);
        }
    }
}
