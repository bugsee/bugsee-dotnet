using System;
using System.IO;
using System.Linq;
using Xunit;

namespace BugseePlugin.Tests.Safety;

/// <summary>
/// Workbook 1.6.4: the tree scan runs over the library source as shipped and fails on any call site that puts an
/// exception's message (or the exception itself) into a throw, a log or a string that reaches a log. The fixture
/// tests prove the scanner CAN fail (a hostile snippet per rule) and does not cry wolf on the audited sink. The
/// scanner's known gaps are listed in the header of RawMessageScanner.cs.
/// </summary>
public class RawMessageScannerTests
{
    private static string LibraryRoot => Path.Combine(RepoPaths.NextRoot, "src", "Bugsee");

    [Fact]
    public void LibrarySourceTreeHasNoRawMessageUse()
    {
        var files = RawMessageScanner.SourceFiles(LibraryRoot).ToList();
        Assert.True(files.Count >= 10, "scanner found suspiciously few files; is the path wrong?");
        Assert.Contains(files, f => f.EndsWith("SafeError.cs"));

        var findings = RawMessageScanner.ScanTree(LibraryRoot);
        Assert.True(
            findings.Count == 0,
            "raw exception text reaches a throw/log/string:\n" +
            string.Join("\n", findings.Select(f => $"  {f.File}:{f.Line} {f.Rule} {f.Snippet}")));
    }

    [Theory]
    [InlineData("Bugsee.Maui")]
    [InlineData("Bugsee.Feedback")]
    [InlineData("Bugsee.Extensions.Logging")]
    public void AddOnPackageSourceHasNoRawMessageUse(string package)
    {
        // Facade plan 3.12: the privacy scan covers every package that ships, not only the core library.
        var root = Path.Combine(RepoPaths.NextRoot, "src", package);
        Assert.True(RawMessageScanner.SourceFiles(root).Any(), "scanner found no source in " + package);
        Assert.Empty(RawMessageScanner.UnreadableNativeSources(root));
        var findings = RawMessageScanner.ScanTree(root);
        Assert.True(
            findings.Count == 0,
            "raw exception text reaches a throw/log/string:\n" +
            string.Join("\n", findings.Select(f => $"  {f.File}:{f.Line} {f.Rule} {f.Snippet}")));
    }

    [Fact]
    public void LibraryHasNoNativeSourceTheScannerCannotRead()
    {
        // Workbook 1.6.4: fail on a language the scanner cannot read. A Java/ObjC/Swift file shipped under
        // src/Bugsee needs its own scanner before it may be added.
        var unreadable = RawMessageScanner.UnreadableNativeSources(LibraryRoot).ToList();
        Assert.True(unreadable.Count == 0, "unscannable sources: " + string.Join(", ", unreadable));
    }

    // ---- the scanner can fail: one hostile fixture per rule ----

    [Theory]
    [InlineData("R1", "class A { void F() { try { } catch (System.Exception ex) { throw new System.InvalidOperationException(ex.Message); } } }")]
    [InlineData("R1", "class A { string F(object e) { return e.Message; } }")]
    [InlineData("R1", "class A { void F() { try { } catch (System.Exception ex) when (ex.Message.Length > 0) { } } }")]
    [InlineData("R2", "class A { string F() { try { return \"\"; } catch (System.Exception ex) { return ex.ToString(); } } }")]
    [InlineData("R2", "class A { object F() { try { return null; } catch (System.Exception ex) { return ex.InnerException; } } }")]
    [InlineData("R3", "class A { string F() { try { return \"\"; } catch (System.Exception ex) { return $\"failed: {ex}\"; } } }")]
    [InlineData("R3", "class A { string F() { try { return \"\"; } catch (System.Exception ex) { return $\"failed: {ex.GetType().Name} {ex}\"; } } }")]
    [InlineData("R4", "class A { string F() { try { return \"\"; } catch (System.Exception ex) { return \"failed: \" + ex; } } }")]
    [InlineData("R4", "class A { string F() { try { return \"\"; } catch (System.Exception ex) { return ex + \" failed\"; } } }")]
    [InlineData("R5", "class A { string F() { try { return \"\"; } catch (System.Exception ex) { return string.Format(\"{0}\", ex); } } }")]
    [InlineData("R6", "class A { void F() { try { } catch (System.Exception ex) { Log(ex); } } void Log(object o) { } }")]
    [InlineData("R6", "class A { void F() { try { } catch (System.Exception ex) { System.Console.WriteLine(ex); } } }")]
    [InlineData("R6", "class A { void F() { try { } catch (System.Exception ex) { throw new System.InvalidOperationException(\"op\", ex); } } }")]
    [InlineData("R6", "class A { void F(System.Text.StringBuilder sb) { try { } catch (System.Exception ex) { sb.Append(ex); } } }")]
    [InlineData("R3", "using System; class A { string F() { try { return \"\"; } catch (Exception ex) { return $\"failed: {ex}\"; } } }")]
    [InlineData("R4", "using System; class A { string F() { try { return \"\"; } catch (Exception error) { return \"failed: \" + error; } } }")]
    [InlineData("R5", "using System; class A { string F() { try { return \"\"; } catch (Exception ex) { return string.Format(\"{0}\", ex); } } }")]
    [InlineData("R6", "using System; class A { void F() { try { } catch (Exception ex) { Log(ex); } } void Log(object o) { } }")]
    [InlineData("R2", "using System; class A { string F() { try { return \"\"; } catch (Exception ex) { return ex.ToString(); } } }")]
    public void HostileFixtureIsFlagged(string rule, string source)
    {
        var findings = RawMessageScanner.Scan("hostile.cs", source);
        Assert.Contains(findings, f => f.Rule == rule);
    }

    [Fact]
    public void AliasOfTheCaughtExceptionIsTracked()
    {
        const string src = "class A { string F() { try { return \"\"; } catch (System.Exception ex) { var copy = ex; return $\"{copy}\"; } } }";
        // 'var copy = ex;' is a one-step alias; the declaration regex does not see it, the alias pass does.
        Assert.Contains(RawMessageScanner.Scan("hostile.cs", src), f => f.Rule == "R3");
    }

    [Fact]
    public void HostileFindingCarriesTheLineNumber()
    {
        const string src = "class A\n{\n  void F()\n  {\n    try { }\n    catch (System.Exception ex)\n    {\n      throw new System.Exception(ex.Message);\n    }\n  }\n}\n";
        var f = RawMessageScanner.Scan("hostile.cs", src).First(x => x.Rule == "R1");
        Assert.Equal(8, f.Line);
    }

    [Fact]
    public void RawStringLiteralIsUnreadableAndFails()
    {
        var findings = RawMessageScanner.Scan("raw.cs", "class A { string s = \"\"\"x\"\"\"; }");
        Assert.Contains(findings, f => f.Rule == "UNREADABLE");
    }

    // ---- and it does not flag the audited patterns ----

    [Fact]
    public void AuditedSinkAndClassNameAreClean()
    {
        const string src = @"
using BugseePlugin.Internal.Safety;
class A
{
    string F()
    {
        try { return """"; }
        catch (System.Exception error)
        {
            // ex.Message in a comment is not code
            var text = ""ex.Message in a string is not code"";
            return SafeError.Describe(""Operation"", error) + $"" {error.GetType().Name}"";
        }
    }
    void G(System.Exception error) { if (error == null) throw new System.ArgumentNullException(nameof(error)); }
}";
        Assert.Empty(RawMessageScanner.Scan("clean.cs", src));
    }

    [Fact]
    public void PlantedConcatenationInARealLibraryFileIsFlagged()
    {
        // Guards against the scanner going blind on the spelling the library really uses (catch (Exception error)).
        var path = Path.Combine(LibraryRoot, "Internal", "Reports", "CompletionGate.cs");
        var real = File.ReadAllText(path);
        const string safe = "SafeError.Describe(\"Report completion callback\", error)";
        Assert.Contains(safe, real);
        Assert.Empty(RawMessageScanner.Scan("CompletionGate.cs", real));
        var planted = real.Replace(safe, "\"Report completion callback failed: \" + error");
        Assert.Contains(RawMessageScanner.Scan("CompletionGate.cs", planted), f => f.Rule == "R4");
    }

    private static string PlantTree(params (string Path, string Source)[] files)
    {
        var root = Path.Combine(Path.GetTempPath(), "bugsee-scan-" + Guid.NewGuid().ToString("N"));
        foreach (var (rel, src) in files)
        {
            var full = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, src);
        }
        return root;
    }

    private const string ReadsMessage = "class C { string F(System.Exception e) { return e.Message; } }";

    [Fact]
    public void TheAuditedReportReasonFileMayReadMessage()
    {
        var root = PlantTree(("Internal/Facade/Exceptions/ReportReason.cs", ReadsMessage));
        try { Assert.Empty(RawMessageScanner.ScanTree(root)); }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void ASameNamedFileElsewhereIsStillScanned()
    {
        var root = PlantTree(("Internal/Other/ReportReason.cs", ReadsMessage), ("ReportReason.cs", ReadsMessage));
        try { Assert.Equal(2, RawMessageScanner.ScanTree(root).Count(f => f.Rule == "R1")); }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void TheAuditedFileIsExemptFromMessageReadsOnlyNotFromTheOtherRules()
    {
        var leak = "class C { string F(System.Exception e) { return $\"x {e}\"; } }";
        var root = PlantTree(("Internal/Facade/Exceptions/ReportReason.cs", leak));
        try { Assert.Contains(RawMessageScanner.ScanTree(root), f => f.Rule == "R3"); }
        finally { Directory.Delete(root, true); }
    }
}
