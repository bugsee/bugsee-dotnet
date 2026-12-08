using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BugseePlugin.Tests.Facade;

/// <summary>The P5 doc must say what the code does, and a source comment must not point at a doc that does not exist.</summary>
public class P5DocsConsistencyTests
{
    private static string Doc() => File.ReadAllText(Path.Combine(RepoPaths.NextRoot, "docs", "facade", "p5-exceptions-reports.md"));

    [Fact]
    public void EveryDocsFacadeReferenceInSourceAndTestsNamesAnExistingFile()
    {
        var refs = new Regex(@"docs/facade/[A-Za-z0-9._-]+\.md");
        var missing = new System.Collections.Generic.List<string>();
        foreach (var dir in new[] { "src", "tests" })
        {
            foreach (var path in Directory.EnumerateFiles(Path.Combine(RepoPaths.NextRoot, dir), "*.cs", SearchOption.AllDirectories)
                         .Where(p => !p.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                                     && !p.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)))
            {
                foreach (Match m in refs.Matches(File.ReadAllText(path)))
                {
                    if (!File.Exists(Path.Combine(RepoPaths.NextRoot, m.Value.Replace('/', Path.DirectorySeparatorChar))))
                    {
                        missing.Add(Path.GetRelativePath(RepoPaths.NextRoot, path) + " -> " + m.Value);
                    }
                }
            }
        }

        Assert.True(missing.Count == 0, "comments point at docs that do not exist:\n  " + string.Join("\n  ", missing));
    }

    [Fact]
    public void TheDocDoesNotPromiseAnAbortWhenTheSdkIsNotRunning()
    {
        var doc = Doc();
        Assert.DoesNotContain("the abort still happens", doc, StringComparison.Ordinal);
        Assert.Contains("no abort", doc, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheDocDoesNotClaimThatP5LeavesTheG0ScannerAlone()
    {
        Assert.DoesNotContain("does not edit the G0-owned scanner", Doc(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheApiTableNamesTheRealCallbackTypes()
    {
        var doc = Doc();
        Assert.Contains("CreateReport(Action<IBugseeExtendedReport?>)", doc, StringComparison.Ordinal);
        Assert.Contains("SetAttachmentsHandler(Func<IBugseeReport, IList<IBugseeAttachment>>?)", doc, StringComparison.Ordinal);
        var live = doc.Split('\n').Where(l => l.StartsWith("| `", StringComparison.Ordinal) && l.Contains("`CreateReport(", StringComparison.Ordinal));
        Assert.All(live, l => Assert.DoesNotContain("BugseeExtendedReportCreationHandler)`,", l, StringComparison.Ordinal));
    }

    [Fact]
    public void TheDocDoesNotPromiseGuardEditsOrAScannerExemption()
    {
        var doc = Doc();
        Assert.DoesNotContain("next-gen-facade-g0-p5-guards", doc, StringComparison.Ordinal);
        Assert.DoesNotContain("exempts exactly", doc, StringComparison.Ordinal);
    }

    [Fact]
    public void NoPublicDelegateTypeIsDeclared()
    {
        var found = Directory.EnumerateFiles(Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Public"), "*.cs", SearchOption.AllDirectories)
            .Where(p => Regex.IsMatch(File.ReadAllText(p), @"public\s+delegate\s"))
            .Select(p => Path.GetFileName(p)).ToList();
        Assert.True(found.Count == 0, "public delegate types trip the ApiSurface guards (generated ctor/BeginInvoke members): " + string.Join(", ", found));
    }

    private static string Source(params string[] parts) =>
        File.ReadAllText(Path.Combine(new[] { RepoPaths.NextRoot, "src", "Bugsee", "Public" }.Concat(parts).ToArray()));

    [Fact]
    public void TheInstallDocStatesTheAbortWhatItSkipsAndTheOptOut()
    {
        var xml = Source("Bugsee.Exceptions.cs");
        var doc = xml.Substring(xml.IndexOf("Installs global hooks", StringComparison.Ordinal), xml.IndexOf("public static void InstallExceptionHandlers", StringComparison.Ordinal) - xml.IndexOf("Installs global hooks", StringComparison.Ordinal));
        Assert.Contains("abort()", doc, StringComparison.Ordinal);
        Assert.Contains("later", doc, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Java", doc, StringComparison.Ordinal);
        Assert.Contains("BugseeExceptionHandlers.DoNotAbort", doc, StringComparison.Ordinal);
    }

    [Fact]
    public void TheOptOutFlagIsDocumentedOnTheEnumAndInTheP5Doc()
    {
        var enumSource = Source("Exceptions", "BugseeExceptionHandlers.cs");
        Assert.DoesNotContain("Not yet implemented", enumSource, StringComparison.Ordinal);
        var flag = enumSource.Substring(enumSource.IndexOf("DoNotAbort", StringComparison.Ordinal) - 700);
        Assert.Contains("abort", flag, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("DoNotAbort", Doc(), StringComparison.Ordinal);
        Assert.Contains("opt-out", Doc(), StringComparison.OrdinalIgnoreCase);
    }
}
