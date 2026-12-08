using System;
using System.IO;
using System.Linq;

namespace BugseePlugin.Bindings.Android.Tests;

/// <summary>Where things are. The binding project's intermediate directory is where the build leaves its products.</summary>
internal static class Paths
{
    public static string NextRoot { get; } = FindNextRoot();
    public static string BindingDir => Path.Combine(NextRoot, "src", "Bugsee.Android.Bindings");
    public static string TestsDir => Path.Combine(NextRoot, "tests", "Bugsee.Android.Bindings.Tests");
    public static string Csproj => Path.Combine(BindingDir, "Bugsee.Android.Bindings.csproj");
    public static string MavenCache => Path.Combine(BindingDir, "obj", "bugsee-maven");
    public static string JavaDir => Path.Combine(BindingDir, "Java");
    public static string Manifest => Path.Combine(BindingDir, "Native", "AndroidManifest.xml");
    public static string SurfaceDoc => Path.Combine(BindingDir, "docs", "binding-surface.md");

    private static string FindNextRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "versions.json")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new InvalidOperationException("versions.json not found above the test output directory");
    }

    /// <summary>The trimmed API the generator consumed (what is actually bound). Searched under the binding's obj directory.</summary>
    public static string ApiXmlFixed()
    {
        var found = Directory.GetFiles(Path.Combine(BindingDir, "obj"), "api.xml.fixed", SearchOption.AllDirectories)
            .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        return found ?? throw new FileNotFoundException("api.xml.fixed not found: build src/Bugsee.Android.Bindings first");
    }

    /// <summary>Every tracked-style file of the binding project and of this test project, minus build output.</summary>
    public static string[] OwnedFiles()
    {
        bool Keep(string f)
        {
            var rel = f.Replace('\\', '/');
            return !rel.Contains("/obj/") && !rel.Contains("/bin/");
        }
        return Directory.GetFiles(BindingDir, "*", SearchOption.AllDirectories).Where(Keep)
            .Concat(Directory.GetFiles(TestsDir, "*", SearchOption.AllDirectories).Where(Keep)).ToArray();
    }
}
