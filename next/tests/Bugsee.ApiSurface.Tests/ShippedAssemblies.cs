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
        // NuGet-only dependencies (the MAUI controls) are not copied next to a library's output: take the reference (lib) dlls from the package cache.
        // The plain net8.0 build of each is enough to resolve names; it is last so anything above wins.
        var cache = Environment.GetEnvironmentVariable("NUGET_PACKAGES")
            ?? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
        if (Directory.Exists(cache))
        {
            foreach (var pkg in Directory.GetDirectories(cache, "microsoft.maui.*"))
            {
                var versions = Directory.GetDirectories(pkg).OrderByDescending(d => d, StringComparer.Ordinal);
                foreach (var v in versions.Take(1))
                {
                    var lib = System.IO.Path.Combine(v, "lib", "net8.0");
                    if (Directory.Exists(lib))
                    {
                        all.AddRange(Directory.GetFiles(lib, "*.dll"));
                    }
                }
            }
        }
        // One file per simple name, first wins (the runtime dir comes first so System.* resolve to the host's).
        return all.GroupBy(f => System.IO.Path.GetFileName(f), StringComparer.OrdinalIgnoreCase).Select(g => g.First());
    }
}

/// <summary>A package the solution ships: its project name, target frameworks and the namespaces its PUBLIC types may use.</summary>
internal sealed record ShippedPackage(string Name, string[] Tfms, string[] AllowedNamespaces)
{
    private static string Meta(string key) =>
        typeof(ShippedPackage).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == key).Value!;

    /// <summary>The dll the package ships for a TFM. Throws when it was not built (a missing package fails the test, loudly).</summary>
    public string DllPath(string tfm)
    {
        var path = System.IO.Path.Combine(Meta("SrcBinRoot"), Name, "bin", Meta("Configuration"), tfm, Name + ".dll");
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("package not built: " + path);
        }
        return path;
    }

    public ShippedAssembly Open(string tfm) => new(tfm, DllPath(tfm));

    /// <summary>The package's own dll plus the binding dlls it carries for that TFM (all of them ship).</summary>
    public IReadOnlyList<ShippedAssembly> OpenWithBindings(string tfm)
    {
        var main = DllPath(tfm);
        var list = new List<ShippedAssembly> { new(tfm, main) };
        foreach (var name in new[] { "Bugsee.Android.Bindings.dll", "Bugsee.iOS.Bindings.dll" })
        {
            var p = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(main)!, name);
            if (File.Exists(p))
            {
                list.Add(new ShippedAssembly(tfm, p));
            }
        }
        return list;
    }
}

internal static class ShippedPackages
{
    private static readonly string[] AllTfms = { "net8.0", "net8.0-android", "net8.0-ios" };

    public static readonly ShippedPackage Library = new(
        "Bugsee", AllTfms, new[] { "BugseePlugin", "BugseePlugin.Platforms" });

    public static readonly ShippedPackage Maui = new(
        "Bugsee.Maui", AllTfms, new[] { "BugseePlugin.Maui" });

    public static readonly ShippedPackage Feedback = new(
        "Bugsee.Feedback", AllTfms, new[] { "BugseePlugin" });

    public static readonly ShippedPackage Logging = new(
        "Bugsee.Extensions.Logging", new[] { "net8.0" }, new[] { "BugseePlugin.Extensions.Logging" });

    public static readonly IReadOnlyList<ShippedPackage> All = new[] { Library, Maui, Feedback, Logging };

    public static ShippedPackage Get(string name) => All.First(p => p.Name == name);

    public static string NextRoot { get; } =
        typeof(ShippedPackages).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "NextRoot").Value!;
}
