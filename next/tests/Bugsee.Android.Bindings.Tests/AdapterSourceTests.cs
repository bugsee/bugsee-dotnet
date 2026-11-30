using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BugseePlugin.Bindings.Android.Tests;

/// <summary>Workbook 2.4.3 (one spelling of the type), 1.6 (no native message in a log or reject).</summary>
public class AdapterSourceTests
{
    private static string[] JavaFiles() => Directory.GetFiles(Paths.JavaDir, "*.java", SearchOption.AllDirectories);

    private static string WrapperJava(string name) =>
        File.ReadAllText(Path.Combine(Paths.JavaDir, "com", "bugsee", "dotnet", "wrapper", name));

    [Fact]
    public void TheWrapperTypeIsSpelledInExactlyOnePlaceAndTheAdapterUsesIt()
    {
        var identity = WrapperJava("WrapperIdentity.java");
        var m = Regex.Match(identity, "static final String TYPE\\s*=\\s*\"([^\"]+)\"\\s*;");
        Assert.True(m.Success, "WrapperIdentity.TYPE not found");
        var type = m.Groups[1].Value;
        Assert.NotEmpty(type);

        // The literal occurs in no other Java file, no manifest, no project file and no transform.
        var others = JavaFiles().Where(f => !f.EndsWith("WrapperIdentity.java", StringComparison.Ordinal))
            .Concat(new[] { Paths.Manifest, Paths.Csproj, Path.Combine(Paths.BindingDir, "Transforms", "Metadata.xml") })
            .Where(f => File.ReadAllText(f).Contains("\"" + type + "\"", StringComparison.Ordinal)).ToArray();
        Assert.True(others.Length == 0, "type string repeated in: " + string.Join(", ", others));
        Assert.Single(Regex.Matches(identity, "\"" + Regex.Escape(type) + "\""));

        var adapter = WrapperJava("DotNetWrapper.java");
        Assert.Matches(@"getWrapperType\(\)\s*\{\s*return WrapperIdentity\.TYPE;", adapter);
    }

    [Fact]
    public void TheWrapperVersionIsGeneratedFromTheProjectAndNotCopiedIntoJava()
    {
        var version = System.Xml.Linq.XDocument.Load(Paths.Csproj).Descendants("BugseeWrapperVersion").Single().Value;
        Assert.Contains("$(BugseeWrapperVersion)", File.ReadAllText(Paths.Csproj));
        Assert.DoesNotContain(JavaFiles(), f => File.ReadAllText(f).Contains("\"" + version + "\"", StringComparison.Ordinal));
    }

    [Fact]
    public void NoNativeMessageOrValueReachesALogOrAnException()
    {
        foreach (var f in JavaFiles())
        {
            var text = File.ReadAllText(f);
            var name = Path.GetFileName(f);
            Assert.DoesNotMatch(@"\.getMessage\s*\(", text);
            Assert.DoesNotMatch(@"\.getLocalizedMessage\s*\(", text);
            Assert.DoesNotMatch(@"printStackTrace", text);
            Assert.DoesNotMatch(@"Log\.[a-z]+\([^;]*,\s*(t|e|ex|throwable)\s*\)", text);
            Assert.True(!Regex.IsMatch(text, @"new\s+\w*(Exception|Error)\s*\("), name + " constructs an exception");
        }
        // The only log call in the whole adapter is the one that names the exception class.
        var logCalls = JavaFiles().SelectMany(f => Regex.Matches(File.ReadAllText(f), @"\bLog\.[a-z]\(").Select(m => f)).ToArray();
        Assert.Single(logCalls);
        Assert.Matches(@"Log\.w\(TAG, operation \+ "" failed: "" \+ t\.getClass\(\)\.getName\(\)\);", WrapperJava("DotNetWrapper.java"));
    }

    [Fact]
    public void ChannelIsStoredFirstInAVolatileFieldAndNothingElseHappensInTheCallback()
    {
        var adapter = WrapperJava("DotNetWrapper.java");
        Assert.Contains("private static volatile BugseeWrapperChannel sChannel;", adapter);
        var body = Regex.Match(adapter, @"onWrapperChannelAvailable\(final BugseeWrapperChannel channel\)\s*\{(.*?)\n    \}", RegexOptions.Singleline).Groups[1].Value;
        var statements = body.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("//", StringComparison.Ordinal)).ToArray();
        Assert.Equal(new[] { "sChannel = channel;" }, statements);
    }
}
