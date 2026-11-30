using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BugseePlugin.ApiSurface.Tests.Fixtures;
using BugseePlugin.ApiSurface.Tests.Rules;
using Xunit;

namespace BugseePlugin.ApiSurface.Tests;

/// <summary>
/// The design-rule guards of docs/facade/design-rules.md. Each rule has (a) fixture tests that prove it CAN fail
/// (hostile code in Fixtures.cs and in string snippets) and (b) a run over the real built packages and sources.
/// </summary>
public class DesignRuleTests
{
    private static bool IsFixture(Type t) => t.Namespace == "BugseePlugin.ApiSurface.Tests.Fixtures";

    private static ShippedAssembly OpenFixtures() =>
        new("net8.0", typeof(BadNullability).Assembly.Location);

    // ---------- rules can fail ----------

    [Fact]
    public void NullabilityRuleFlagsAnObliviousPublicSignature()
    {
        using var asm = OpenFixtures();
        var v = DesignRules.Nullability(asm.Assembly, t => IsFixture(t) && t.Name == "BadNullability");
        Assert.Contains(v, x => x.Where.Contains("BadNullability.Name"));
    }

    [Fact]
    public void NullabilityRuleAcceptsAnnotatedSignatures()
    {
        using var asm = OpenFixtures();
        Assert.Empty(DesignRules.Nullability(asm.Assembly, t => IsFixture(t) && t.Name.StartsWith("Good", StringComparison.Ordinal)));
    }

    [Fact]
    public void NullabilityRuleSkipsTheCompilerGeneratedMembersOfAnAnnotatedDelegate()
    {
        using var asm = OpenFixtures();
        Assert.Empty(DesignRules.Nullability(asm.Assembly, t => IsFixture(t) && t.Name == "GoodDelegate"));
    }

    [Fact]
    public void NullabilityRuleStillFlagsTheInvokeOfAnObliviousDelegate()
    {
        using var asm = OpenFixtures();
        var v = DesignRules.Nullability(asm.Assembly, t => IsFixture(t) && t.Name == "BadDelegate");
        Assert.Contains(v, x => x.Where.EndsWith("BadDelegate.Invoke", StringComparison.Ordinal));
    }

    [Fact]
    public void AsyncNamingRuleFlagsTaskReturningMembersWithoutTheSuffixAndAsyncVoid()
    {
        using var asm = OpenFixtures();
        var v = DesignRules.AsyncNaming(asm.Assembly, t => IsFixture(t) && t.Name == "BadAsync").Select(x => x.Where).ToList();
        Assert.Contains(v, w => w.Contains("BadAsync.Flush"));
        Assert.Contains(v, w => w.Contains("BadAsync.Count"));
        Assert.Contains(v, w => w.Contains("BadAsync.Poke"));
        Assert.Contains(v, w => w.Contains("BadAsync.FireAndForget"));
    }

    [Fact]
    public void AsyncNamingRuleAcceptsTheAsyncSuffix()
    {
        using var asm = OpenFixtures();
        Assert.Empty(DesignRules.AsyncNaming(asm.Assembly, t => IsFixture(t) && t.Name == "GoodSurface"));
    }

    [Fact]
    public void LegacySynchronousNamesAreTheDocumentedOnes()
    {
        // Plan section 2: these old names keep returning Task; every other Task member ends in Async.
        Assert.Equal(
            new[] { "DeleteCollectedDataOnDevice", "LogException", "LogUnhandledException", "Stop" },
            DesignRules.LegacyAsyncNames.OrderBy(x => x, StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void ObsoleteRuleFlagsAMissingMessageAndAnErrorLevel()
    {
        using var asm = OpenFixtures();
        var v = DesignRules.ObsoleteMessages(asm.Assembly, t => IsFixture(t) && t.Name == "BadObsolete").Select(x => x.Where).ToList();
        Assert.Contains(v, w => w.Contains("BadObsolete.NoMessage"));
        Assert.Contains(v, w => w.Contains("BadObsolete.Erroring"));
    }

    [Fact]
    public void ObsoleteRuleAcceptsAMessageWithoutErrorLevel()
    {
        using var asm = OpenFixtures();
        Assert.Empty(DesignRules.ObsoleteMessages(asm.Assembly, t => IsFixture(t) && t.Name == "GoodSurface"));
    }

    [Fact]
    public void MirrorRuleFlagsMembersOnOnlyOneSide()
    {
        using var asm = OpenFixtures();
        var v = DesignRules.Mirror(
            asm.Assembly.GetType(typeof(MirrorStaticBad).FullName!)!,
            asm.Assembly.GetType(typeof(IMirrorBad).FullName!)!).Select(x => x.Where).ToList();
        Assert.Contains(v, w => w.Contains("MissingOnInterface"));
        Assert.Contains(v, w => w.Contains("OnlyOnInterface"));
        Assert.Contains(v, w => w.Contains("Different"));
        Assert.DoesNotContain(v, w => w.Contains("Present"));
    }

    [Fact]
    public void ParityRuleFlagsADifferenceBetweenTargetFrameworksButNotInPlatforms()
    {
        var net = new Dictionary<string, IReadOnlyCollection<string>>
        {
            ["BugseePlugin.Bugsee"] = new[] { "IsSupported", "Launch" },
        };
        var android = new Dictionary<string, IReadOnlyCollection<string>>
        {
            ["BugseePlugin.Bugsee"] = new[] { "IsSupported" },
            ["BugseePlugin.Platforms.AndroidOnly"] = new[] { "X" },
        };
        var v = DesignRules.Parity(net, "net8.0", android, "net8.0-android").Select(x => x.Where).ToList();
        Assert.Contains(v, w => w.Contains("BugseePlugin.Bugsee") && w.Contains("Launch"));
        Assert.DoesNotContain(v, w => w.Contains("AndroidOnly"));
    }

    // ---------- the rules hold for the real packages ----------

    public static TheoryData<string, string> PackageTfms() => PublicSurfaceTests.PackageTfms();

    [Theory]
    [MemberData(nameof(PackageTfms))]
    public void RealPackagesObeyTheReflectionRules(string package, string tfm)
    {
        using var asm = ShippedPackages.Get(package).Open(tfm);
        bool Public(Type t) => t.IsVisible;
        var all = DesignRules.Nullability(asm.Assembly, Public)
            .Concat(DesignRules.AsyncNaming(asm.Assembly, Public))
            .Concat(DesignRules.ObsoleteMessages(asm.Assembly, Public))
            .ToList();
        Assert.True(all.Count == 0, string.Join("\n", all.Select(x => x.Rule + " " + x.Where)));
    }

    [Fact]
    public void IBugseeMirrorsTheStaticBugseeOnEveryTargetFramework()
    {
        foreach (var tfm in ShippedPackages.Library.Tfms)
        {
            using var asm = ShippedPackages.Library.Open(tfm);
            var v = DesignRules.Mirror(asm.Assembly.GetType("BugseePlugin.Bugsee")!, asm.Assembly.GetType("BugseePlugin.IBugsee")!);
            Assert.True(v.Count == 0, tfm + ": " + string.Join("; ", v.Select(x => x.Where)));
        }
    }

    [Fact]
    public void ThePublicSurfaceIsTheSameOnEveryTargetFrameworkOutsidePlatforms()
    {
        foreach (var package in ShippedPackages.All.Where(p => p.Tfms.Length > 1))
        {
            using var net = package.Open("net8.0");
            var baseline = DesignRules.Surface(net.Assembly, t => t.IsVisible);
            if (package == ShippedPackages.Library)
            {
                Assert.NotEmpty(baseline);
            }
            foreach (var tfm in package.Tfms.Where(t => t != "net8.0"))
            {
                using var other = package.Open(tfm);
                var v = DesignRules.Parity(baseline, "net8.0", DesignRules.Surface(other.Assembly, t => t.IsVisible), tfm);
                Assert.True(v.Count == 0, package.Name + ": " + string.Join("; ", v.Select(x => x.Where)));
            }
        }
    }

    // ---------- source rules ----------

    [Theory]
    [InlineData("S2", "class A { async void F() { await System.Threading.Tasks.Task.Yield(); } }")]
    public void LibraryRulesCanFail(string rule, string source)
    {
        Assert.Contains(SourceRules.ScanLibraryFile("x.cs", source), v => v.Rule == rule);
    }

    [Theory]
    [InlineData("S1", "class A { int F(System.Threading.Tasks.Task<int> t) { return t.Result; } }")]
    [InlineData("S1", "class A { void F(System.Threading.Tasks.Task t) { t.Wait(); } }")]
    [InlineData("S1", "class A { void F(System.Threading.Tasks.Task t) { t.GetAwaiter().GetResult(); } }")]
    [InlineData("S3", "class A { void F() { System.Threading.Tasks.Task.Run(() => 1); } }")]
    [InlineData("S3", "class A { void F(System.Threading.SynchronizationContext c) { c.Post(null, null); } }")]
    [InlineData("S4", "class A { async System.Threading.Tasks.Task F(System.Threading.Tasks.Task t) { await t; } }")]
    public void FacadeRulesCanFail(string rule, string source)
    {
        Assert.Contains(SourceRules.ScanFacadeFile("src/Bugsee/Internal/Facade/Core/X.cs", source), v => v.Rule == rule);
    }

    [Fact]
    public void ThrowInPublicNeedsAnExceptionDocInTheSameFile()
    {
        const string bad = "namespace BugseePlugin { public static class B { public static void F() { throw new System.Exception(); } } }";
        const string documented = "namespace BugseePlugin { public static class B { /// <exception cref=\"System.Exception\">always</exception>\n public static void F() { throw new System.Exception(); } } }";
        Assert.Contains(SourceRules.ScanFacadeFile("src/Bugsee/Public/B.cs", bad), v => v.Rule == "S5");
        Assert.DoesNotContain(SourceRules.ScanFacadeFile("src/Bugsee/Public/B.cs", documented), v => v.Rule == "S5");
        // Outside Public/, a throw is an internal detail the guard contains.
        Assert.DoesNotContain(SourceRules.ScanFacadeFile("src/Bugsee/Internal/Facade/Core/B.cs", bad), v => v.Rule == "S5");
    }

    [Fact]
    public void CleanFacadeCodeProducesNothing()
    {
        const string ok = "class A { async System.Threading.Tasks.Task<int> F(System.Threading.Tasks.Task<int> t) { return await t.ConfigureAwait(false); } }";
        Assert.Empty(SourceRules.ScanFacadeFile("src/Bugsee/Internal/Facade/Core/A.cs", ok));
        Assert.Empty(SourceRules.ScanLibraryFile("a.cs", ok));
    }

    [Fact]
    public void WordsInCommentsAndStringsAreNotCode()
    {
        const string text = "class A { /* t.Result and async void */ string S = \"t.Wait() Task.Run(\"; // await x;\n}";
        Assert.Empty(SourceRules.ScanFacadeFile("src/Bugsee/Internal/Facade/Core/A.cs", text));
        Assert.Empty(SourceRules.ScanLibraryFile("a.cs", text));
    }

    private static IEnumerable<string> Sources(params string[] relativeRoots) =>
        relativeRoots
            .Select(r => Path.Combine(ShippedPackages.NextRoot, r))
            .Where(Directory.Exists)
            .SelectMany(r => Directory.EnumerateFiles(r, "*.cs", SearchOption.AllDirectories))
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(p => p == "obj" || p == "bin"));

    [Fact]
    public void LibrarySourceObeysTheLibraryRules()
    {
        var files = Sources("src/Bugsee", "src/Bugsee.Maui", "src/Bugsee.Feedback", "src/Bugsee.Extensions.Logging").ToList();
        Assert.True(files.Count > 50, "suspiciously few source files; wrong root?");
        var v = files.SelectMany(f => SourceRules.ScanLibraryFile(Path.GetRelativePath(ShippedPackages.NextRoot, f), File.ReadAllText(f))).ToList();
        Assert.True(v.Count == 0, string.Join("\n", v.Select(x => x.Rule + " " + x.Where)));
    }

    [Fact]
    public void FacadeSourceObeysTheFacadeRules()
    {
        var facade = Sources("src/Bugsee/Public", "src/Bugsee/Internal/Facade", "src/Bugsee.Maui", "src/Bugsee.Feedback", "src/Bugsee.Extensions.Logging")
            .Concat(Sources("src/Bugsee/Platforms").Where(f => f.Contains(Path.DirectorySeparatorChar + "Facade" + Path.DirectorySeparatorChar)))
            .ToList();
        Assert.Contains(facade, f => f.EndsWith("Guard.cs", StringComparison.Ordinal));
        var v = facade.SelectMany(f => SourceRules.ScanFacadeFile(Path.GetRelativePath(ShippedPackages.NextRoot, f), File.ReadAllText(f))).ToList();
        Assert.True(v.Count == 0, string.Join("\n", v.Select(x => x.Rule + " " + x.Where)));
    }
}
