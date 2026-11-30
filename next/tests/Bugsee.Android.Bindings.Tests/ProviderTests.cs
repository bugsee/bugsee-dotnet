using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace BugseePlugin.Bindings.Android.Tests;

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

    private const string HoldKey = "com.bugsee.wrapper-hold";

    private static bool ManifestDeclaresHoldOn(string manifest)
    {
        var android = "http://schemas.android.com/apk/res/android";
        return XDocument.Parse(manifest).Descendants("meta-data").Any(e =>
            (string?)e.Attribute(XName.Get("name", android)) == HoldKey &&
            (string?)e.Attribute(XName.Get("value", android)) == "true");
    }

    /// <summary>
    /// Blanks out comments and string/char literals (regular, verbatim, interpolated text, raw) so a mention in a
    /// comment or a string is not taken for a call. Newlines are kept. Interpolation holes are blanked too, which
    /// can only hide a caller, never invent one; nobody releases the hold from inside an interpolated string.
    /// </summary>
    internal static string StripCommentsAndLiterals(string src)
    {
        var o = new System.Text.StringBuilder(src.Length);
        int i = 0, n = src.Length;
        char At(int k) => k < n ? src[k] : '\0';
        while (i < n)
        {
            char c = src[i];
            if (c == '/' && At(i + 1) == '/')
            {
                while (i < n && src[i] != '\n') i++;
            }
            else if (c == '/' && At(i + 1) == '*')
            {
                i += 2;
                while (i < n && !(src[i] == '*' && At(i + 1) == '/')) { if (src[i] == '\n') o.Append('\n'); i++; }
                i += 2;
                o.Append(' ');
            }
            else if (c == '"' && At(i + 1) == '"' && At(i + 2) == '"')
            {
                int q = 0;
                while (At(i + q) == '"') q++;
                i += q;
                while (i < n)
                {
                    int r = 0;
                    while (At(i + r) == '"') r++;
                    if (r >= q) { i += r; break; }
                    if (src[i] == '\n') o.Append('\n');
                    i += Math.Max(r, 1);
                }
                o.Append(' ');
            }
            else if (c == '"' || c == '\'' || ((c == '@' || c == '$') && (At(i + 1) == '"' || ((At(i + 1) == '@' || At(i + 1) == '$') && At(i + 2) == '"'))))
            {
                bool verbatim = false;
                while (src[i] != '"' && src[i] != '\'') { if (src[i] == '@') verbatim = true; i++; }
                char quote = src[i++];
                while (i < n)
                {
                    if (src[i] == '\\' && !verbatim && quote == '"' || src[i] == '\\' && quote == '\'') { i += 2; continue; }
                    if (src[i] == quote)
                    {
                        if (verbatim && At(i + 1) == quote) { i += 2; continue; }
                        i++;
                        break;
                    }
                    if (src[i] == '\n') { o.Append('\n'); if (!verbatim) break; }
                    i++;
                }
                o.Append(' ');
            }
            else { o.Append(c); i++; }
        }
        return o.ToString();
    }

    private static readonly Regex NotifyCall = new(@"\bDotNetWrapper\s*\.\s*notifyWrapperReady\s*\(", RegexOptions.IgnoreCase);

    internal static bool SourceCallsNotifyWrapperReady(string src) => NotifyCall.IsMatch(StripCommentsAndLiterals(src));

    /// <summary>True when a managed C# source under next/src/Bugsee calls DotNetWrapper.notifyWrapperReady (bin/obj excluded).</summary>
    private static bool ManagedCallerExists(string srcDir) =>
        Directory.EnumerateFiles(srcDir, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(s => s is "obj" or "bin"))
            .Any(f => SourceCallsNotifyWrapperReady(File.ReadAllText(f)));

    [Fact]
    public void NoSecondProviderExistsAndTheHoldKeyIsTheSdksOwn()
    {
        Assert.Single(XDocument.Parse(File.ReadAllText(Paths.Manifest)).Descendants("provider"));
        var coreClasses = BuildProducts.NestedZipEntryBytes();
        Assert.Contains(HoldKey, System.Text.Encoding.UTF8.GetString(coreClasses));
    }

    /// <summary>
    /// The pairing rule in one place. The hold and its release are one change: a manifest that holds with nobody to
    /// release blacks every recording out forever; a caller of the release with no hold is the half-wired state the
    /// facade phase must not ship (the hold would never be requested, so the privacy window stays open).
    /// Null when the two halves agree.
    /// </summary>
    internal static string? HoldPairingProblem(bool holdDeclaredOn, bool managedCallerExists)
    {
        if (holdDeclaredOn && !managedCallerExists)
        {
            return "hold is declared on but no managed code calls DotNetWrapper.notifyWrapperReady: every recording would stay black";
        }
        if (!holdDeclaredOn && managedCallerExists)
        {
            return "managed code calls DotNetWrapper.notifyWrapperReady but the manifest does not declare com.bugsee.wrapper-hold=true: " +
                   "the change that adds the call must add the meta-data (decision: hold ON by default)";
        }
        return null;
    }

    [Fact]
    public void HoldIsNeverOnWithoutAManagedCallerThatReleasesIt()
    {
        var on = ManifestDeclaresHoldOn(File.ReadAllText(Paths.Manifest));
        var caller = ManagedCallerExists(Path.Combine(Paths.NextRoot, "src", "Bugsee"));
        Assert.True(HoldPairingProblem(on, caller) == null,
            $"hold declared on = {on}, managed caller of notifyWrapperReady exists = {caller}: {HoldPairingProblem(on, caller)}");
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    public void HoldPairingFlagsEitherHalfAlone(bool on, bool caller, bool problem)
    {
        Assert.Equal(problem, HoldPairingProblem(on, caller) != null);
    }

    [Fact]
    public void TheHoldGuardCanFail()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            Assert.False(ManagedCallerExists(dir));
            File.WriteAllText(Path.Combine(dir, "X.cs"), "class X { void F() { DotNetWrapper.notifyWrapperReady(); } }");
            Assert.True(ManagedCallerExists(dir));

            // a mention in a comment or a string is not a caller (a TODO comment must not turn the guard green)
            foreach (var notCall in new[]
            {
                "// TODO: the facade must call DotNetWrapper.notifyWrapperReady() here\nclass A {}",
                "/* DotNetWrapper.notifyWrapperReady(); */ class A {}",
                "class A { string s = \"DotNetWrapper.notifyWrapperReady()\"; }",
                "class A { string s = @\"x \"\" notifyWrapperReady()\"; }",
                "class A { string s = \"\"\"\nnotifyWrapperReady()\n\"\"\"; }",
                // a declaration (interface or adapter method) or an unrelated receiver is not a call of the binding
                "interface IZ { void NotifyWrapperReady(); }",
                "class A { void NotifyWrapperReady() { } }",
                "class A { void F(IZ z) { z.NotifyWrapperReady(); } }",
            })
                Assert.False(SourceCallsNotifyWrapperReady(notCall), notCall);
            // real calls after a comment or a string on the same line still count
            Assert.True(SourceCallsNotifyWrapperReady("class A { void F() { var s = \"a//b\"; /* c */ DotNetWrapper.NotifyWrapperReady(); } }"));

            Assert.True(ManifestDeclaresHoldOn(
                "<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\"><application><meta-data android:name=\"com.bugsee.wrapper-hold\" android:value=\"true\"/></application></manifest>"));
        }
        finally { Directory.Delete(dir, true); }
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
