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
    public void TheApiTableNamesTheRestoredDelegates()
    {
        var doc = Doc();
        Assert.Contains("CreateReport(BugseeExtendedReportCreationHandler)", doc, StringComparison.Ordinal);
        Assert.Contains("SetAttachmentsHandler(BugseeAttachmentsHandler?)", doc, StringComparison.Ordinal);
        Assert.DoesNotContain("CreateReport(Action<", doc, StringComparison.Ordinal);
        Assert.DoesNotContain("SetAttachmentsHandler(Func<", doc, StringComparison.Ordinal);
    }
}
