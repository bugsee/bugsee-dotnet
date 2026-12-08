using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;
using Xunit;

namespace BugseePlugin.Bindings.iOS.Tests;

/// <summary>
/// P1: the iOS feedback binding (src/Bugsee.Feedback.iOS.Bindings), facade plan I1/H2. The add-on is a Swift SOURCE package
/// (github.com/bugsee/feedback-spm), so it is fetched at a pinned commit (checksum first), built into our own xcframework next
/// to a small Objective-C glue against the exact core, and reached through that glue only (the Swift class has a mangled runtime
/// name, and the SDK holds the listener weakly).
/// </summary>
public class FeedbackBindingTests
{
    private static string Dir => Path.Combine(Paths.NextRoot, "src", "Bugsee.Feedback.iOS.Bindings");
    private static string File_(string relative) => Path.Combine(Dir, relative);
    private static string Read(string relative) => File.ReadAllText(File_(relative));
    private static JsonElement Native() => JsonDocument.Parse(Read("native.json")).RootElement;
    private static string Pin(string name) => Native().GetProperty(name).GetString()!;
    private static JsonElement Versions() => JsonDocument.Parse(File.ReadAllText(Path.Combine(Paths.NextRoot, "versions.json"))).RootElement;
    private static string Prop(string name) =>
        XDocument.Load(Path.Combine(Paths.NextRoot, "build", "Versions.props")).Descendants(name).Single().Value.Trim();
    private static string FixturePackageSwift() => File.ReadAllText(Path.Combine(Paths.Fixtures, "feedback-Package.swift.7.2.0"));

    // ---- the pin: one source (versions.json), mirrored, and tied to the real Package.swift of the tag

    [Fact]
    public void NativeJsonMirrorsTheFeedbackPinsInVersionsJson()
    {
        var ios = Versions().GetProperty("ios");
        var source = ios.GetProperty("feedbackSource");
        Assert.Equal(ios.GetProperty("feedbackSdk").GetString(), Pin("feedbackSdk"));
        Assert.Equal(Prop("BugseeIosFeedbackSdkVersion"), Pin("feedbackSdk"));
        Assert.Equal(source.GetProperty("repository").GetString(), Pin("repository"));
        Assert.Equal(source.GetProperty("tag").GetString(), Pin("tag"));
        Assert.Equal(source.GetProperty("tagCommit").GetString(), Pin("tagCommit"));
        Assert.Equal(source.GetProperty("tarballSha256").GetString(), Pin("tarballSha256"));
        Assert.EndsWith("/archive/" + Pin("tagCommit") + ".tar.gz", Pin("tarballUrl"));
    }

    [Fact]
    public void TheAddOnIsBuiltAgainstExactlyTheCoreWePin()
    {
        // The add-on's Package.swift pins the core with `exact:`: the SPI "may change in any core release".
        var m = Regex.Match(FixturePackageSwift(), @"\.package\(url:\s*""https://github.com/bugsee/spm"",\s*exact:\s*""([^""]+)""\)");
        Assert.True(m.Success, "feedback Package.swift has no exact core pin");
        Assert.Equal(Prop("BugseeIosSdkVersion"), m.Groups[1].Value);
        Assert.Equal(Pin("coreSdkVersion"), m.Groups[1].Value);
    }

    [Fact]
    public void PackageSwiftFixtureIsTheFileOfTheTag()
    {
        var bytes = File.ReadAllBytes(Path.Combine(Paths.Fixtures, "feedback-Package.swift.7.2.0"));
        var header = Encoding.ASCII.GetBytes("blob " + bytes.Length + "\0");
        var all = header.Concat(bytes).ToArray();
        Assert.Equal(Pin("packageSwiftBlob"), Convert.ToHexString(SHA1.HashData(all)).ToLowerInvariant());
    }

    [Fact]
    public void FetchScriptVerifiesTheChecksumBeforeUnpacking()
    {
        var script = Read("scripts/fetch-feedback.sh");
        var sha = script.IndexOf("shasum -a 256", StringComparison.Ordinal);
        var compare = script.IndexOf("checksum mismatch", StringComparison.Ordinal);
        var untar = script.IndexOf("tar ", sha, StringComparison.Ordinal);
        Assert.True(sha > 0 && compare > sha && untar > compare, "fetch-feedback.sh must hash, compare, and only then unpack");
        Assert.Contains("native.json", script);
        Assert.DoesNotMatch("[0-9a-f]{64}", script);
    }

    [Fact]
    public void FetchScriptRejectsATarballWithTheWrongChecksum()
    {
        var dir = Directory.CreateTempSubdirectory("bugsee-feedback-fetch-test").FullName;
        try
        {
            var bogus = Path.Combine(dir, "bogus.tar.gz");
            File.WriteAllText(bogus, "not the feedback source");
            var psi = new ProcessStartInfo("/bin/bash") { RedirectStandardError = true, RedirectStandardOutput = true };
            psi.ArgumentList.Add(File_("scripts/fetch-feedback.sh"));
            psi.ArgumentList.Add("--tarball");
            psi.ArgumentList.Add(bogus);
            using var p = Process.Start(psi)!;
            var err = p.StandardError.ReadToEnd();
            p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            Assert.NotEqual(0, p.ExitCode);
            Assert.Contains("checksum mismatch", err);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void BuildScriptRefusesAnUnpinnedCoreAndNeverTouchesTheNetwork()
    {
        var script = Read("scripts/build-feedback.sh");
        Assert.Contains("exact:", script);                      // reads the add-on's own core pin and compares
        Assert.Contains("native.json", script);
        Assert.Contains("Bugsee.xcframework", script);          // the verified core of the sibling binding, never a download
        Assert.DoesNotMatch(@"curl|wget|git clone|swift package resolve", script);
        Assert.Contains("BUILD_LIBRARY_FOR_DISTRIBUTION=YES", script);
        Assert.Contains("-create-xcframework", script);
    }

    [Fact]
    public void BuildScriptDoesNotVerifyTheEmittedSwiftInterface()
    {
        // The add-on has a public class named like its module (BugseeFeedback.BugseeFeedback). Swift 6.3 (Xcode 26.x) prints
        // module-qualified names in the .swiftinterface ("BugseeFeedback.BugseeFeedbackMessageType") that then resolve to the
        // class and fail "failed to verify module interface". The .NET binding only consumes the Objective-C header and the
        // binary, never the textual interface, so the verification is switched off (the sources are the vendor's, unmodified).
        var script = Read("scripts/build-feedback.sh");
        // Measured: the Xcode setting SWIFT_VERIFY_EMITTED_MODULE_INTERFACE=NO does NOT remove the SwiftVerifyEmittedModuleInterface
        // tasks of a package build (CI run 46578956705 still failed on BugseeFeedback.private.swiftinterface); the swiftc driver
        // flag, unwrapped (with -Xfrontend it is still ignored), does. Library evolution stays on, interfaces are still emitted.
        Assert.Contains("OTHER_SWIFT_FLAGS=-no-verify-emitted-module-interface", script);
        Assert.DoesNotMatch(@"-configuration .*SWIFT_VERIFY_EMITTED_MODULE_INTERFACE=NO", script); // comments may mention it
        Assert.DoesNotMatch(@"OTHER_SWIFT_FLAGS=.*-Xfrontend", script);
        Assert.Contains("BUILD_LIBRARY_FOR_DISTRIBUTION=YES", script);
        // The effective interface-related facts reach the log, so a CI failure is diagnosable without another round trip.
        Assert.Contains("SwiftVerifyEmittedModuleInterface", script);
        Assert.Contains("xcodebuild -version", script);
    }

    [Fact]
    public void NativeIsIgnoredAndNoBinaryIsCommitted()
    {
        Assert.Contains("native/", File.ReadAllLines(File_(".gitignore")));
        var binary = new[] { ".a", ".dylib", ".so", ".zip", ".o", ".framework", ".xcframework", ".tar.gz" };
        foreach (var file in Directory.EnumerateFiles(Dir, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(Dir, file).Replace('\\', '/');
            if (rel.StartsWith("native/") || rel.StartsWith("bin/") || rel.StartsWith("obj/")) continue;
            Assert.DoesNotContain(binary, ext => rel.EndsWith(ext, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void TheProjectReferencesTheBuiltFrameworkAndTheCoreBinding()
    {
        var csproj = Regex.Replace(Read("Bugsee.Feedback.iOS.Bindings.csproj"), "<!--.*?-->", string.Empty, RegexOptions.Singleline);
        Assert.Contains("<TargetFramework>net8.0-ios</TargetFramework>", csproj);
        Assert.Matches("<NativeReference Include=\"native/BugseeFeedbackNet.xcframework\">\\s*<Kind>Framework</Kind>\\s*<SmartLink>false</SmartLink>", csproj);
        Assert.Contains("Bugsee.iOS.Bindings.csproj", csproj);
        Assert.Contains("$(BugseeIosDeploymentTarget)", csproj);
        Assert.DoesNotMatch("<SupportedOSPlatformVersion>\\d", csproj);
        Assert.Contains("<InternalsVisibleTo Include=\"Bugsee.Feedback\" />", csproj);
    }

    // ---- the glue: header, source, bindings

    private static string Header() => ObjcSource.StripComments(Read("glue/include/BGSNetFeedback.h"));
    private static string Source() => ObjcSource.StripComments(Read("glue/src/BGSNetFeedback.m"));

    private static string[] HeaderClassSelectors() =>
        Regex.Matches(Header(), @"^\s*\+\s*\([^)]*(?:\([^)]*\)[^)]*)*\)\s*([^;]+);", RegexOptions.Multiline)
            .Select(m =>
            {
                var parts = Regex.Matches(m.Groups[1].Value, @"(\w+)\s*:\s*\(").Select(x => x.Groups[1].Value + ":").ToList();
                return parts.Count > 0 ? string.Concat(parts) : m.Groups[1].Value.Trim().Split(' ')[0];
            }).OrderBy(x => x, StringComparer.Ordinal).ToArray();

    private static string[] BoundSelectors() =>
        Regex.Matches(ObjcSource.StripComments(Read("ApiDefinition.cs")), "Export\\s*\\(\\s*\"([^\"]+)\"")
            .Select(m => m.Groups[1].Value).OrderBy(x => x, StringComparer.Ordinal).ToArray();

    [Fact]
    public void TheBindingIsExactlyTheGlueHeaderAndInternal()
    {
        Assert.Equal(new[] { "ensureRegistered", "isAvailable", "setGreeting:", "setHandlersReceived:sent:", "show" }, HeaderClassSelectors());
        Assert.Equal(HeaderClassSelectors(), BoundSelectors());
        var api = ObjcSource.StripComments(Read("ApiDefinition.cs"));
        Assert.Contains("[Internal]", api);
        Assert.DoesNotMatch(@"(^|\n)\s*(public\s+)?interface\s", Regex.Replace(api, @"\[Internal\]\s*\[BaseType[^\]]*\]\s*interface", string.Empty));
    }

    [Fact]
    public void TheGlueWritesNoLogsAndFormatsNoErrorText()
    {
        Assert.DoesNotMatch(@"NSLog|os_log|printf|NSError|localizedDescription|userInfo|\[exception (reason|description|name)\]|\.reason\b", Source() + Header());
    }

    [Fact]
    public void TheGlueNeverWaitsAndRegistersExactlyOnceThroughTheSdksOwnCall()
    {
        var src = Source();
        Assert.DoesNotMatch(@"dispatch_sync|dispatch_semaphore_wait|dispatch_group_wait|waitUntilDone:\s*(YES|1|true)|@synchronized|NSLock", src);
        Assert.Single(Regex.Matches(src, @"\[BugseeFeedback register\]"));
        Assert.Single(Regex.Matches(src, @"\[BugseeFeedback shared\] showFeedbackUI|\[feedback showFeedbackUI\]"));
    }

    [Fact]
    public void ShowIsAMainThreadHopThatNeverBlocks()
    {
        var hop = Regex.Replace(ObjcSource.Body(Source(), @"static void BGSNetFeedbackRunOnMain\(dispatch_block_t block\)"), @"\s+", string.Empty);
        Assert.Matches(@"if\(\[NSThreadisMainThread\]\)\{block\(\);\}else\{dispatch_async\(dispatch_get_main_queue\(\),block\);\}", hop);
        Assert.Contains("BGSNetFeedbackRunOnMain(", ObjcSource.Body(Source(), @"\+\s*\(void\)show"));
    }

    [Fact]
    public void TheListenerIsHeldStronglyBecauseTheSdkHoldsItWeakly()
    {
        var src = Source();
        Assert.Matches(@"static\s+BGSNetFeedbackListener\s*\*\s*gBGSNetFeedbackListener", src);
        Assert.Contains("gBGSNetFeedbackListener =", ObjcSource.Body(src, @"\+\s*\(void\)setHandlersReceived:"));
    }

    // ---- the glue on the host, against a stub of the add-on

    [Fact]
    public async Task GlueLogicBehavesOnTheHostAgainstAStubAddOn()
    {
        if (!OperatingSystem.IsMacOS() || !File.Exists("/usr/bin/xcrun")) return;   // needs the Xcode command line tools
        var psi = new ProcessStartInfo("/bin/bash") { RedirectStandardOutput = true, RedirectStandardError = true };
        psi.ArgumentList.Add(File_("scripts/test-glue-host.sh"));
        using var p = Process.Start(psi)!;
        var stdoutTask = p.StandardOutput.ReadToEndAsync();
        var stderrTask = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(TimeSpan.FromMinutes(3)))
        {
            p.Kill(entireProcessTree: true);
            Assert.Fail("feedback glue host run timed out");
        }
        var stdout = await stdoutTask;
        var stderr = await stderrTask;
        Assert.True(p.ExitCode == 0, stdout + stderr);
        Assert.Contains("feedback glue host tests: all passed", stdout);
    }

    [NativeFeedbackFact]
    public void TheBuiltFrameworkExportsTheGlueAndLinksTheCore()
    {
        var binary = File_("native/BugseeFeedbackNet.xcframework/ios-arm64/BugseeFeedbackNet.framework/BugseeFeedbackNet");
        var nm = Run("nm", "-gU", binary);
        Assert.Contains("_OBJC_CLASS_$_BGSNetFeedback", nm);
        Assert.Contains("_OBJC_CLASS_$_BugseeFeedbackAutoRegister", nm);
        Assert.Contains("@rpath/Bugsee.framework/Bugsee", Run("otool", "-L", binary));
    }

    private static string Run(string file, params string[] args)
    {
        var psi = new ProcessStartInfo(file) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        var o = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return o;
    }

    // ---- docs

    [Fact]
    public void TheDocNamesTheBoundMembersTheDecisionAndWhatWasNotVerified()
    {
        var doc = Read("docs/binding-surface.md");
        foreach (var s in HeaderClassSelectors()) Assert.Contains("`" + s + "`", doc);
        Assert.Contains("_TtC", doc);                  // why the glue exists: the Swift runtime name
        Assert.Contains("weak", doc, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Not verified", doc);
    }
}

internal sealed class NativeFeedbackFactAttribute : FactAttribute
{
    public NativeFeedbackFactAttribute()
    {
        var f = Path.Combine(Paths.NextRoot, "src", "Bugsee.Feedback.iOS.Bindings", "native", "BugseeFeedbackNet.xcframework");
        if (!Directory.Exists(f)) Skip = "native/BugseeFeedbackNet.xcframework not built: run scripts/fetch-feedback.sh then scripts/build-feedback.sh";
    }
}
