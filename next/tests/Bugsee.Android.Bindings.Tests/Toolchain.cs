using System.IO;
using System.Linq;

namespace BugseePlugin.Bindings.Android.Tests;

/// <summary>The JDK and android.jar the binding build resolved (written by the build to obj/bugsee-maven/toolchain.txt).</summary>
internal sealed class Toolchain
{
    public string Javac { get; init; } = "";
    public string Java { get; init; } = "";
    public string AndroidJar { get; init; } = "";

    public static Toolchain Load()
    {
        var path = Path.Combine(Paths.MavenCache, "toolchain.txt");
        var map = File.ReadAllLines(path).Where(l => l.Length > 0)
            .Select(p => p.Split('=', 2)).ToDictionary(p => p[0], p => p[1]);
        return new Toolchain { Javac = map["javac"], Java = map["java"], AndroidJar = map["androidjar"] };
    }
}
