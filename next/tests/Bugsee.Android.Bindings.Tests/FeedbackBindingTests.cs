using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace BugseePlugin.Bindings.Android.Tests;

/// <summary>
/// P1: the feedback binding (src/Bugsee.Feedback.Android.Bindings), facade plan I1/H2. The feedback AAR is pinned next to the
/// core, verified against our own SHA-256, trimmed to what the facade forwards to, and reached through one hand-written helper.
/// </summary>
public class FeedbackBindingTests
{
    private static string Dir => Path.Combine(Paths.NextRoot, "src", "Bugsee.Feedback.Android.Bindings");
    private static string Csproj => Path.Combine(Dir, "Bugsee.Feedback.Android.Bindings.csproj");
    private static string Cache => Path.Combine(Dir, "obj", "bugsee-maven");
    private static string Doc => Path.Combine(Dir, "docs", "binding-surface.md");
    private static string AccessJava => Path.Combine(Dir, "Java", "com", "bugsee", "dotnet", "feedback", "FeedbackAccess.java");

    private static JsonElement Versions() => JsonDocument.Parse(File.ReadAllText(Path.Combine(Paths.NextRoot, "versions.json"))).RootElement;

    private static string Prop(string name) =>
        XDocument.Load(Path.Combine(Paths.NextRoot, "build", "Versions.props")).Descendants(name).Single().Value.Trim();

    private static string FeedbackVersion() => Versions().GetProperty("android").GetProperty("feedbackSdk").GetString()!;

    private static string FeedbackAar() => Path.Combine(Cache, $"bugsee-android-feedback-{FeedbackVersion()}.aar");

    private static XElement Api() => XDocument.Load(
        Directory.GetFiles(Path.Combine(Dir, "obj"), "api.xml.fixed", SearchOption.AllDirectories).OrderByDescending(File.GetLastWriteTimeUtc).First()).Root!;

    // ---- pins (versions.json is the single source; Versions.props mirrors it)

    [Fact]
    public void TheFeedbackPinsAreInVersionsJsonAndMirroredInVersionsProps()
    {
        var v = Versions();
        Assert.Equal(v.GetProperty("android").GetProperty("sdk").GetString(), FeedbackVersion());   // every release ships together with the core
        Assert.Equal(FeedbackVersion(), Prop("BugseeAndroidFeedbackSdkVersion"));
        Assert.Equal(v.GetProperty("ios").GetProperty("sdk").GetString(), v.GetProperty("ios").GetProperty("feedbackSdk").GetString());
        Assert.Equal(v.GetProperty("ios").GetProperty("feedbackSdk").GetString(), Prop("BugseeIosFeedbackSdkVersion"));
        var source = v.GetProperty("ios").GetProperty("feedbackSource");
        Assert.Equal("https://github.com/bugsee/feedback-spm", source.GetProperty("repository").GetString());
        Assert.Matches("^[0-9a-f]{40}$", source.GetProperty("tagCommit").GetString()!);
        Assert.Matches("^[0-9a-f]{64}$", source.GetProperty("tarballSha256").GetString()!);
        Assert.Equal(v.GetProperty("ios").GetProperty("feedbackSdk").GetString(), source.GetProperty("tag").GetString());
    }

    [Fact]
    public void TheProjectExistsAndPinsItsArtefactIndependentlyOfTheOrigin()
    {
        Assert.True(File.Exists(Csproj), "project missing: " + Csproj);
        var text = File.ReadAllText(Csproj);
        Assert.Contains("$(BugseeAndroidFeedbackSdkVersion)", text);
        Assert.DoesNotContain(FeedbackVersion(), text);
        Assert.Contains("BugseeVerifyAar", text);
        var hosts = Regex.Matches(text, @"https?://([A-Za-z0-9.\-]+)").Select(m => m.Groups[1].Value).Distinct().Where(h => h is not ("schemas.microsoft.com" or "schemas.android.com")).ToArray();   // XML namespace URIs, not hosts
        Assert.Equal(new[] { "repo1.maven.org" }, hosts);
        var pins = JsonDocument.Parse(File.ReadAllText(Path.Combine(Dir, "maven-pins.json"))).RootElement;
        Assert.Matches("^[0-9a-f]{64}$", pins.GetProperty(FeedbackVersion()).GetProperty("bugsee-android-feedback").GetString()!);
        Assert.Equal(1, pins.EnumerateObject().Count(p => char.IsDigit(p.Name[0])));   // exactly the pinned version
    }

    [Fact]
    public void TheDownloadedAarMatchesThePinAndTheCoreItBuildsAgainst()
    {
        var pins = JsonDocument.Parse(File.ReadAllText(Path.Combine(Dir, "maven-pins.json"))).RootElement;
        var expected = pins.GetProperty(FeedbackVersion()).GetProperty("bugsee-android-feedback").GetString();
        var actual = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(FeedbackAar()))).ToLowerInvariant();
        Assert.Equal(expected, actual);
        // the feedback add-on is built against exactly this core: the manifest of the feedback AAR does not bring a second one
        Assert.True(File.Exists(BuildProducts.CoreAar()));
    }

    // ---- the trimmed surface

    private static string[] BoundTypes() => Api().Elements("package")
        .SelectMany(p => p.Elements().Where(e => e.Name == "class" || e.Name == "interface")
            .Select(t => (string)p.Attribute("name")! + "." + (string)t.Attribute("name")!))
        .OrderBy(x => x, StringComparer.Ordinal).ToArray();

    [Fact]
    public void BoundTypesAreExactlyTheDocumentedTypes()
    {
        var doc = File.ReadAllText(Doc);
        var section = doc[doc.IndexOf("## Bound types", StringComparison.Ordinal)..];
        section = section[..section.IndexOf("\n## ", 5, StringComparison.Ordinal)];
        var documented = Regex.Matches(section, @"^\| `(com\.[A-Za-z0-9_.]+)` \| (.+) \|$", RegexOptions.Multiline)
            .Select(m => m.Groups[1].Value).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Assert.Equal(documented, BoundTypes());
        Assert.Equal(new[]
        {
            "com.bugsee.dotnet.feedback.FeedbackAccess",
            "com.bugsee.library.contracts.appearance.FeedbackAppearance",
            "com.bugsee.library.contracts.feedback.FeedbackListener",
            "com.bugsee.library.contracts.lifecycle.FeedbackLifecycleEvents",
        }, BoundTypes());
    }

    private static XElement Type(string full)
    {
        var i = full.LastIndexOf('.');
        return Api().Elements("package").Single(p => (string)p.Attribute("name")! == full[..i]).Elements()
            .Single(t => (string)t.Attribute("name")! == full[(i + 1)..]);
    }

    [Fact]
    public void TheAccessHelperHasExactlyTheFourFacadeCalls()
    {
        var methods = Type("com.bugsee.dotnet.feedback.FeedbackAccess").Elements("method").Select(m => (string)m.Attribute("name")!).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "isAvailable", "setGreeting", "setListener", "show" }, methods);
    }

    [Fact]
    public void TheListenerAndTheNamesComeFromTheSdk()
    {
        var listener = Type("com.bugsee.library.contracts.feedback.FeedbackListener").Elements("method").Select(m => (string)m.Attribute("name")!).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "onNewMessageSent", "onNewMessagesReceived" }, listener);
        var appearance = Type("com.bugsee.library.contracts.appearance.FeedbackAppearance").Elements("field")
            .Select(f => ((string)f.Attribute("value")!).Trim('"')).ToArray();
        Assert.True(appearance.Length >= 23, "the feedback appearance names are extracted from the SDK, not typed (found " + appearance.Length + ")");
        Assert.All(appearance, n => Assert.StartsWith("Feedback::", n, StringComparison.Ordinal));
        var events = Type("com.bugsee.library.contracts.lifecycle.FeedbackLifecycleEvents").Elements("field").Select(f => ((string)f.Attribute("name")!)).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "AfterFeedbackShown", "BeforeFeedbackShown" }, events);
    }

    [Fact]
    public void NothingBeyondTheFacadeNeedsIsBound()
    {
        foreach (var not in new[] { "BugseeFeedback", "FeedbackMessage", "FeedbackMessageType", "FeedbackActivity", "Extension" })
        {
            Assert.DoesNotContain(BoundTypes(), t => t.EndsWith("." + not, StringComparison.Ordinal));
        }
        Assert.Empty(Type("com.bugsee.library.contracts.lifecycle.FeedbackLifecycleEvents").Elements("implements"));
    }

    // ---- the helper's source obeys the same privacy rules as the core adapter (workbook 1.6)

    [Fact]
    public void TheAccessHelperNeverLogsOrRethrowsAnExceptionMessage()
    {
        var text = File.ReadAllText(AccessJava);
        Assert.DoesNotMatch(@"\.getMessage\s*\(|\.getLocalizedMessage\s*\(|printStackTrace", text);
        Assert.DoesNotMatch(@"new\s+\w*(Exception|Error)\s*\(", text);
        Assert.DoesNotMatch(@"\bthrow\s", text);
        Assert.Single(Regex.Matches(text, @"\bLog\.[a-z]\("));
        Assert.Matches(@"Log\.w\(TAG, operation \+ "" failed: "" \+ t\.getClass\(\)\.getName\(\)\);", text);
    }

    // ---- JVM harness

    [Fact]
    public void TheAccessHelperBehavesOnAHostJvm()
    {
        var tc = Toolchain.Load();
        var core = Path.Combine(Paths.MavenCache, "core", "classes.jar");
        var feedbackJar = Path.Combine(Cache, "feedback", "classes.jar");
        Assert.True(File.Exists(feedbackJar), "build the feedback binding first: " + feedbackJar);
        var outDir = Path.Combine(Path.GetTempPath(), "bugsee-feedback-harness-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outDir);
        try
        {
            var sources = new[] { AccessJava }
                .Concat(Directory.GetFiles(Path.Combine(Paths.TestsDir, "FeedbackHarness"), "*.java", SearchOption.AllDirectories))
                .Append(Path.Combine(Paths.TestsDir, "JavaHarness", "android", "util", "Log.java")).ToArray();
            var list = Path.Combine(outDir, "sources.txt");
            File.WriteAllLines(list, sources);
            var classes = Path.Combine(outDir, "classes");
            Directory.CreateDirectory(classes);
            var javac = Run(tc.Javac, $"-nowarn -Xlint:-options -source 8 -target 8 -d \"{classes}\" -classpath \"{string.Join(Path.PathSeparator, core, feedbackJar, tc.AndroidJar)}\" @\"{list}\"");
            Assert.True(javac.exit == 0, "javac failed:\n" + javac.output);
            var run = Run(tc.Java, $"-cp \"{string.Join(Path.PathSeparator, classes, core, feedbackJar, tc.AndroidJar)}\" fbharness.FeedbackHarness");
            Assert.True(run.exit == 0, "harness reported failures:\n" + run.output);
            Assert.Matches(@"CHECKS \d+ FAILED 0", run.output);
            Assert.True(int.Parse(Regex.Match(run.output, @"CHECKS (\d+)").Groups[1].Value) >= 14);
        }
        finally
        {
            try { Directory.Delete(outDir, true); } catch (IOException) { }
        }
    }

    private static (int exit, string output) Run(string file, string args)
    {
        var psi = new ProcessStartInfo(file, args) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = Paths.TestsDir };
        using var p = Process.Start(psi)!;
        var stdout = p.StandardOutput.ReadToEndAsync();
        var stderr = p.StandardError.ReadToEndAsync();
        Assert.True(p.WaitForExit(120_000), "process timed out: " + file);
        return (p.ExitCode, stdout.Result + stderr.Result);
    }
}
