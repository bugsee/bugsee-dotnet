using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BugseePlugin.Tests.Safety;
using Xunit;

namespace BugseePlugin.Tests.Facade.Exceptions;

/// <summary>
/// The report reason is the exception's Message (plan F1) and is read in exactly one audited file. That file must pass the
/// shared source scanner as it is (P5 does not own the scanner and does not ask for an exemption), and no other file may read a
/// Message in any spelling (member access or property pattern).
/// </summary>
public class ReportReasonSourceTests
{
    private const string Reader = "Internal/Facade/Exceptions/ReportReason.cs";

    // Property patterns over a breadcrumb record's Message (breadcrumb text, not an exception); both files say so in a comment.
    private static readonly string[] BreadcrumbRecordFiles =
    {
        "Internal/Adapters/Android/AndroidSpecs.cs",
        "Internal/Adapters/iOS/IosEventMapping.cs",
        // P4: reads the breadcrumb record text (the customer breadcrumb message, not native error text) around the filter
        "Internal/Facade/Capture/NativeBreadcrumbGlue.cs",
    };

    private static string SrcRoot() => Path.Combine(RepoPaths.NextRoot, "src", "Bugsee");

    private static string StripComments(string text) =>
        Regex.Replace(Regex.Replace(text, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//[^\r\n]*", "");

    [Fact]
    public void TheAuditedReaderPassesTheSharedScannerWithoutAnExemption()
    {
        var path = Path.Combine(SrcRoot(), Reader.Replace('/', Path.DirectorySeparatorChar));
        var findings = RawMessageScanner.Scan(Reader, File.ReadAllText(path));
        Assert.True(findings.Count == 0, string.Join("\n", findings.Select(f => f.File + ":" + f.Line + " " + f.Rule + " " + f.Snippet)));
    }

    [Fact]
    public void OnlyTheAuditedReaderReadsAMessageInAnySpelling()
    {
        var spelling = new Regex(@"\.\s*Message\b|\{\s*Message\s*:|,\s*Message\s*:");
        var offenders = new System.Collections.Generic.List<string>();
        foreach (var path in Directory.EnumerateFiles(SrcRoot(), "*.cs", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(SrcRoot(), path).Replace(Path.DirectorySeparatorChar, '/');
            if (relative.StartsWith("obj/", StringComparison.Ordinal) || relative.StartsWith("bin/", StringComparison.Ordinal) || relative == Reader
                || BreadcrumbRecordFiles.Contains(relative))
            {
                continue;
            }
            var code = StripComments(File.ReadAllText(path));
            if (spelling.IsMatch(code))
            {
                offenders.Add(relative);
            }
        }
        Assert.True(offenders.Count == 0, "reads a Message outside " + Reader + ":\n  " + string.Join("\n  ", offenders));
    }

    [Fact]
    public void TheAuditedReaderReadsTheMessage()
    {
        var code = File.ReadAllText(Path.Combine(SrcRoot(), Reader.Replace('/', Path.DirectorySeparatorChar)));
        Assert.Matches(@"Message", StripComments(code));
    }
}
