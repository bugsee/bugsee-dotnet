using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace BugseePlugin.ApiSurface.Tests;

/// <summary>One built shipped assembly, read through MetadataLoadContext.</summary>
internal sealed class ShippedAssembly : IDisposable
{
    private readonly MetadataLoadContext _context;

    public ShippedAssembly(string tfm, string path)
    {
        Tfm = tfm;
        Path = path;
        var resolver = new PathAssemblyResolver(ReferenceAssemblies(tfm, path));
        _context = new MetadataLoadContext(resolver);
        Assembly = _context.LoadFromAssemblyPath(path);
    }

    public string Tfm { get; }
    public string Path { get; }
    public Assembly Assembly { get; }
    public string Name => Assembly.GetName().Name!;

    public void Dispose() => _context.Dispose();

    private static IEnumerable<string> ReferenceAssemblies(string tfm, string path)
    {
        var all = new List<string>();
        all.AddRange(Directory.GetFiles(System.IO.Path.GetDirectoryName(typeof(object).Assembly.Location)!, "*.dll"));
        all.AddRange(Directory.GetFiles(System.IO.Path.GetDirectoryName(path)!, "*.dll"));
        var packs = System.IO.Path.Combine(Environment.GetEnvironmentVariable("DOTNET_ROOT") ?? "", "packs");
        if (Directory.Exists(packs))
        {
            var prefix = tfm.EndsWith("-android", StringComparison.Ordinal) ? "Microsoft.Android.Ref." : tfm.EndsWith("-ios", StringComparison.Ordinal) ? "Microsoft.iOS.Ref." : null;
            if (prefix != null)
            {
                foreach (var pack in Directory.GetDirectories(packs, prefix + "*"))
                {
                    all.AddRange(Directory.GetFiles(pack, "*.dll", SearchOption.AllDirectories).Where(f => f.Contains("/ref/", StringComparison.Ordinal)));
                }
            }
        }
        // One file per simple name, first wins (the runtime dir comes first so System.* resolve to the host's).
        return all.GroupBy(f => System.IO.Path.GetFileName(f), StringComparer.OrdinalIgnoreCase).Select(g => g.First());
    }
}

/// <summary>Locates the built shipped assemblies (src/Bugsee for all three TFMs, the bindings, the add-on packages).</summary>
internal static class ShippedAssemblies
{
    public static readonly string[] Tfms = { "net8.0", "net8.0-android", "net8.0-ios" };

    private static string Meta(string key) =>
        typeof(ShippedAssemblies).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == key).Value!;

    public static string NextRoot { get; } = Meta("NextRoot");
    private static string LibraryBin { get; } = Meta("ShippedLibraryDir");

    /// <summary>Every dll the Bugsee package would ship for a TFM: the library and the bindings it carries.</summary>
    public static IReadOnlyList<ShippedAssembly> ForTfm(string tfm)
    {
        var dir = System.IO.Path.Combine(LibraryBin, tfm);
        var main = System.IO.Path.Combine(dir, "Bugsee.dll");
        if (!File.Exists(main))
        {
            throw new FileNotFoundException("not built: " + main);
        }
        var result = new List<ShippedAssembly> { new(tfm, main) };
        foreach (var name in new[] { "Bugsee.Android.Bindings.dll", "Bugsee.iOS.Bindings.dll" })
        {
            var p = System.IO.Path.Combine(dir, name);
            if (File.Exists(p))
            {
                result.Add(new ShippedAssembly(tfm, p));
            }
        }
        return result;
    }
}
