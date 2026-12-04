using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BugseePlugin.Tests.Facade.LifecycleArea;

/// <summary>
/// Source guards over the phase (b) platform seam files (Platforms/{Android,iOS}/Facade/Lifecycle): the platform really
/// provides the seam (otherwise the runtime silently gets the neutral one) and stays thin and free of what the design
/// rules forbid in platform code. Comments and strings do not count.
/// </summary>
public class PlatformSeamGuardTests
{
    private static string Dir(string platform) => Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Platforms", platform, "Facade", "Lifecycle");

    private static string Strip(string src) =>
        Regex.Replace(src, @"//[^\n]*|/\*.*?\*/|""(?:[^""\\\n]|\\.)*""", " ", RegexOptions.Singleline);

    private static IEnumerable<(string File, string Text)> Files(string dir) =>
        !Directory.Exists(dir) ? Enumerable.Empty<(string, string)>()
            : Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(s => s is "obj" or "bin"))
                .Select(f => (f, File.ReadAllText(f)));

    /// <summary>True when a file provides CreateLifecycleNative and a seam that reports IsAvailable => true and starts the platform host.</summary>
    internal static bool ProvidesIosSeam(string dir) =>
        Files(dir).Select(f => Strip(f.Text)).Any(t =>
            Regex.IsMatch(t, @"CreateLifecycleNative\s*\(")
            && Regex.IsMatch(t, @"IsAvailable\s*=>\s*true")
            && Regex.IsMatch(t, @"IosPlatformHost\s*\.\s*EnsureStarted\s*\(\s*\)"));

    private static readonly (string Name, string Pattern)[] Forbidden =
    {
        ("posting or threads", @"\b(Task\s*\.\s*Run|Task\s*\.\s*Factory|ThreadPool|new\s+Thread|Thread\s*\.|Timer|BeginInvoke|InvokeOnMainThread|DispatchQueue|Handler\s*\(|\.Post\s*\()"),
        ("native error text", @"\.\s*Message\b|\.\s*StackTrace\b|\bex\s*\.\s*ToString"),
        ("logging", @"\b(Console|Debug|Trace)\s*\.|\bLog\s*\.|NSLog"),
        ("locks or state (logic belongs in Internal)", @"\block\s*\(|\bMonitor\s*\.|\bInterlocked\b"),
    };

    internal static IReadOnlyList<string> Problems(string dir, int maxLines = 220)
    {
        var problems = new List<string>();
        foreach (var (file, text) in Files(dir))
        {
            var name = Path.GetFileName(file);
            if (text.Split('\n').Length > maxLines) problems.Add(name + ": longer than " + maxLines + " lines, move logic to Internal/**");
            var stripped = Strip(text);
            foreach (var (what, pattern) in Forbidden)
            {
                if (Regex.IsMatch(stripped, pattern)) problems.Add(name + ": " + what);
            }
        }
        return problems;
    }

    [Fact]
    public void TheIosRuntimeSeamIsAvailableAndStartsThePlatformHost()
    {
        Assert.True(ProvidesIosSeam(Dir("iOS")),
            "an iOS CreateLifecycleNative seam with IsAvailable => true that starts IosPlatformHost must exist");
    }

    /// <summary>Every BugseeNative call in the folder other than the two launch-option reads (comments and strings do not count).</summary>
    internal static IReadOnlyList<string> NativeCallProblems(string dir)
    {
        var problems = new List<string>();
        foreach (var (file, text) in Files(dir))
        {
            foreach (Match m in Regex.Matches(Strip(text), @"\bBugseeNative\s*\.\s*(\w+)"))
            {
                var name = m.Groups[1].Value;
                if (name != "GetLaunchOptions" && name != "GetHostLaunchOptions") problems.Add(Path.GetFileName(file) + " calls BugseeNative." + name);
            }
        }
        return problems;
    }

    [Fact]
    public void TheAndroidPlatformSeamFilesAreThinAndClean()
    {
        Assert.Empty(Problems(Dir("Android")));
    }

    [Fact]
    public void TheIosPlatformSeamFilesAreThinAndClean()
    {
        Assert.Empty(Problems(Dir("iOS")));
    }

    [Fact]
    public void TheIosLifecycleSeamCallsOnlyTheLaunchOptionReadsOnBugseeNative()
    {
        // IosLaunchAndPinsTests' wrapper-exchange guard skips Platforms/iOS/Facade/**, so this folder owns its own rule: the only public-SDK
        // calls here are the customer-facing launch-option reads, never a wrapper exchange.
        Assert.Empty(NativeCallProblems(Dir("iOS")));
    }

    [Fact]
    public void TheNativeCallGuardCanFail()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            File.WriteAllText(Path.Combine(dir, "A.cs"), "class X { object F() => BugseeNative.GetLaunchOptions() ?? BugseeNative.GetHostLaunchOptions(); }");
            Assert.Empty(NativeCallProblems(dir));
            File.WriteAllText(Path.Combine(dir, "A.cs"), "class X { void F() { BugseeNative.SetUserIdentifier(null); } }");
            Assert.NotEmpty(NativeCallProblems(dir));
            File.WriteAllText(Path.Combine(dir, "A.cs"), "class X { void F() { BugseeNative . Event(null); } }");
            Assert.NotEmpty(NativeCallProblems(dir));
            File.WriteAllText(Path.Combine(dir, "A.cs"), "// BugseeNative.SetUserIdentifier\nclass X { string s = \"BugseeNative.Event\"; }");
            Assert.Empty(NativeCallProblems(dir));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void TheGuardsCanFail()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            Assert.False(ProvidesIosSeam(dir));
            var good = "partial class R { partial void CreateLifecycleNative(ref INativeLifecycle? n) { n = new L(); } }\n"
                + "class L { public bool IsAvailable => true; void S() { IosPlatformHost.EnsureStarted(); } }";
            File.WriteAllText(Path.Combine(dir, "A.cs"), good);
            Assert.True(ProvidesIosSeam(dir));
            Assert.Empty(Problems(dir));
            File.WriteAllText(Path.Combine(dir, "A.cs"), good.Replace("IsAvailable => true", "IsAvailable => false"));
            Assert.False(ProvidesIosSeam(dir));
            File.WriteAllText(Path.Combine(dir, "A.cs"), good.Replace("IosPlatformHost.EnsureStarted()", "Other()"));
            Assert.False(ProvidesIosSeam(dir));
            File.WriteAllText(Path.Combine(dir, "A.cs"), "// " + good.Replace("\n", "\n// "));
            Assert.False(ProvidesIosSeam(dir));

            foreach (var bad in new[]
            {
                "class X { void F() { Task.Run(() => { }); } }",
                "class X { string F(System.Exception e) { return e.Message; } }",
                "class X { void F() { Console.WriteLine(1); } }",
                "class X { object o = new object(); void F() { lock (o) { } } }",
            })
            {
                File.WriteAllText(Path.Combine(dir, "A.cs"), bad);
                Assert.NotEmpty(Problems(dir));
            }

            File.WriteAllText(Path.Combine(dir, "A.cs"), string.Join("\n", Enumerable.Repeat("// x\nint a;", 200)));
            Assert.NotEmpty(Problems(dir, maxLines: 50));
            // a comment or a string that mentions a forbidden thing is fine
            File.WriteAllText(Path.Combine(dir, "A.cs"), "// Task.Run is not used\nclass X { string s = \"e.Message lock (\"; }");
            Assert.Empty(Problems(dir));
        }
        finally { Directory.Delete(dir, true); }
    }
}
