using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Bugsee.Android.Bindings.Tests;

/// <summary>Workbook 2.2 (provider at initOrder 200 that cannot be stripped), 2.2.5, and the hold decision.</summary>
public class ProviderTests
{
    private static readonly XNamespace A = "http://schemas.android.com/apk/res/android";

    /// <summary>
    /// The pattern the Gradle plugin strips with, up to release 4.0.6. From 4.0.7 the strip is the closed list below
    /// instead (Android sync report; plugin v4.1.1 ExtensionSpec.kt). We satisfy both.
    /// </summary>
    private static readonly Regex LegacyStripPattern = new(@"^.*\.Bugsee[A-Za-z0-9_]+InitProvider$");

    /// <summary>The nine exact names plugin 4.0.7 and later strip (ExtensionSpec.KNOWN at tag v4.1.1).</summary>
    private static readonly string[] PluginStripList =
    {
        "com.bugsee.library.BugseeFeedbackInitProvider",
        "com.bugsee.library.BugseeRemotingInitProvider",
        "com.bugsee.library.compose.BugseeComposeInitProvider",
        "com.bugsee.library.BugseeNdkInitProvider",
        "com.bugsee.library.BugseeOkHttpInitProvider",
        "com.bugsee.library.BugseeKtor2InitProvider",
        "com.bugsee.library.BugseeKtor3InitProvider",
        "com.bugsee.library.BugseeCronetInitProvider",
        "com.bugsee.library.BugseeLeakInitProvider",
    };

    private static XElement ProviderIn(string manifestXml)
    {
        var doc = XDocument.Parse(manifestXml);
        return doc.Descendants("provider").Single();
    }

    [Fact]
    public void ProviderIsDeclaredAtInitOrder200AndIsNotExported()
    {
        var p = ProviderIn(File.ReadAllText(Paths.Manifest));
        Assert.Equal("200", (string?)p.Attribute(A + "initOrder"));
        Assert.Equal("false", (string?)p.Attribute(A + "exported"));
        Assert.StartsWith("${applicationId}.", (string?)p.Attribute(A + "authorities"), StringComparison.Ordinal);
    }

    [Fact]
    public void ProviderClassNameCannotBeStrippedByAnyPluginRelease()
    {
        var name = (string)ProviderIn(File.ReadAllText(Paths.Manifest)).Attribute(A + "name")!;
        Assert.Empty(LegacyStripPattern.Matches(name));
        Assert.DoesNotContain(name, PluginStripList);
        // and it must not be spelled in the "com.bugsee.library" package the SDK's own providers live in
        Assert.DoesNotContain(".library.", name, StringComparison.Ordinal);
    }

    [Fact]
    public void TheStripPatternMatchesWhatItShouldAndSoCanFail()
    {
        // Proves the guard above is not vacuous: the SDK's own provider names do match.
        Assert.Single(LegacyStripPattern.Matches("com.bugsee.library.BugseeNdkInitProvider"));
        Assert.Single(LegacyStripPattern.Matches("com.bugsee.dotnet.wrapper.BugseeWrapperInitProvider"));
        Assert.Empty(LegacyStripPattern.Matches("com.bugsee.dotnet.wrapper.DotNetWrapperInitProvider"));
    }

    [Fact]
    public void ProviderRunsBeforeTheCoreProviderAndOurSourceExtendsTheBaseClass()
    {
        var core = ProviderIn(BuildProducts.ReadEntryText(BuildProducts.CoreAar(), "AndroidManifest.xml"));
        var coreOrder = int.Parse((string)core.Attribute(A + "initOrder")!);
        var ours = int.Parse((string)ProviderIn(File.ReadAllText(Paths.Manifest)).Attribute(A + "initOrder")!);
        Assert.True(ours > coreOrder, $"initOrder {ours} must be above the core provider's {coreOrder}");

        var name = (string)ProviderIn(File.ReadAllText(Paths.Manifest)).Attribute(A + "name")!;
        var source = Path.Combine(Paths.JavaDir, name.Replace('.', Path.DirectorySeparatorChar) + ".java");
        Assert.True(File.Exists(source), "provider class not found at " + source);
        Assert.Matches(@"extends\s+BugseeExtensionInitProviderBase\b", File.ReadAllText(source));
        Assert.Contains("onExtensionCreate", File.ReadAllText(source));
    }

    [Fact]
    public void PackagedWrapperAarCarriesTheSameProviderAndItsClass()
    {
        var packaged = ProviderIn(BuildProducts.ReadEntryText(BuildProducts.WrapperAar(), "AndroidManifest.xml"));
        var source = ProviderIn(File.ReadAllText(Paths.Manifest));
        Assert.Equal((string)source.Attribute(A + "name")!, (string)packaged.Attribute(A + "name")!);
        Assert.Equal("200", (string)packaged.Attribute(A + "initOrder")!);
        var cls = ((string)packaged.Attribute(A + "name")!).Replace('.', '/') + ".class";
        Assert.True(BuildProducts.NestedZipHasEntry(BuildProducts.WrapperAar(), "classes.jar", cls));
        Assert.True(BuildProducts.NestedZipHasEntry(BuildProducts.WrapperAar(), "classes.jar", "com/bugsee/dotnet/wrapper/DotNetWrapper.class"));
    }

    [Fact]
    public void NoProviderCanBeStrippedBecauseNoSecondProviderExistsAndTheStartupHoldIsOnByDecision()
    {
        var manifest = File.ReadAllText(Paths.Manifest);
        Assert.Single(XDocument.Parse(manifest).Descendants("provider"));
        // The hold key is the SDK's own; confirm it exists in this SDK so the check below is meaningful.
        var holdKey = "com.bugsee." + "wrapper-hold";
        var coreClasses = BuildProducts.NestedZipEntryBytes();
        Assert.Contains(holdKey, System.Text.Encoding.UTF8.GetString(coreClasses));

        // Decided: the hold ships ON. Exactly one meta-data entry, the SDK's key, value true.
        XNamespace android = "http://schemas.android.com/apk/res/android";
        var meta = XDocument.Parse(manifest).Descendants("meta-data").ToList();
        var entry = Assert.Single(meta);
        Assert.Equal(holdKey, (string)entry.Attribute(android + "name")!);
        Assert.Equal("true", (string)entry.Attribute(android + "value")!);
    }

    [Fact]
    public void TheManagedSideCanReleaseTheHold()
    {
        // The hold is only safe because the adapter exposes the release the managed layer calls.
        var java = File.ReadAllText(Path.Combine(Paths.JavaDir, "com", "bugsee", "dotnet", "wrapper", "DotNetWrapper.java"));
        Assert.Contains("public static void notifyWrapperReady()", java);
        Assert.Contains("channel.onWrapperReady()", java);
    }
}
