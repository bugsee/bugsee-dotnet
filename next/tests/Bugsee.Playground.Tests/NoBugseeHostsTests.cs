using System.Text.RegularExpressions;
using Xunit;

namespace Bugsee.Playground.Tests;

/// <summary>No file of the Playground (app, core, tests, docs) names a host operated by Bugsee; only bugsee.example.com is allowed.</summary>
public class NoBugseeHostsTests
{
    // A lower-case host ending in bugsee.<tld>, or a dotted host under it. C# namespaces (Bugsee.Playground.Core), package ids and
    // bugsee.example.com do not match: the tld list is closed and case-sensitive.
    private static readonly Regex Host = new(@"(?<![A-Za-z0-9])(?:[a-z0-9-]+\.)*bugsee\.(?:com|io|net|org|co|app|dev|cloud|ai)(?![A-Za-z0-9])", RegexOptions.Compiled);
    private static readonly string[] Dirs = { "samples/Bugsee.Playground.Core", "samples/Bugsee.Playground.Maui", "tests/Bugsee.Playground.Tests", "docs/playground" };
    private static readonly HashSet<string> SkipDirs = new() { "bin", "obj" };
    private static readonly HashSet<string> TextExt = new(StringComparer.OrdinalIgnoreCase)
        { ".cs", ".xaml", ".csproj", ".json", ".md", ".xml", ".plist", ".props", ".targets", ".txt", ".yml", ".yaml", ".sh", ".py", ".log" };

    public static IEnumerable<string> Scan(string text) => Host.Matches(text).Select(m => m.Value).Where(h => h != "bugsee.example.com");

    private static string NextRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, "Bugsee.Next.sln"))) d = d.Parent;
        return d?.FullName ?? throw new InvalidOperationException("next/ not found above " + AppContext.BaseDirectory);
    }

    private static IEnumerable<string> Files(string dir)
    {
        foreach (var f in Directory.EnumerateFiles(dir))
        {
            if (TextExt.Contains(Path.GetExtension(f))) yield return f;
        }
        foreach (var sub in Directory.EnumerateDirectories(dir).Where(s => !SkipDirs.Contains(Path.GetFileName(s))))
        {
            foreach (var f in Files(sub)) yield return f;
        }
    }

    [Fact]
    public void The_scan_finds_hosts_and_allows_the_example_host()
    {
        // Built from parts so this file does not contain a host itself.
        var api = "api." + "bugsee" + ".com";
        var io = "bugsee" + ".io";
        Assert.Equal(new[] { api }, Scan($"https://{api}/v2 and https://bugsee.example.com"));
        Assert.Equal(new[] { io }, Scan($"x {io} y"));
        Assert.Empty(Scan("using Bugsee.Playground.Core; com.bugsee.playground.maui; BugseePlugin.Bugsee.App"));
    }

    [Fact]
    public void No_playground_file_names_a_bugsee_operated_host()
    {
        var root = NextRoot();
        var found = new List<string>();
        var count = 0;
        foreach (var dir in Dirs)
        {
            foreach (var f in Files(Path.Combine(root, dir)))
            {
                count++;
                foreach (var h in Scan(File.ReadAllText(f))) found.Add($"{Path.GetRelativePath(root, f)}: {h}");
            }
        }
        Assert.True(count > 50, "the scan looked at too few files: " + count);
        Assert.True(found.Count == 0, "Bugsee hosts found:\n" + string.Join("\n", found));
    }
}
