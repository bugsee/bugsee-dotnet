using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace BugseePlugin.Bindings.Android.Tests;

/// <summary>Reads the pinned version and the build's downloaded artefacts.</summary>
internal static class BuildProducts
{
    public static string PinnedSdkVersion()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Paths.NextRoot, "versions.json")));
        return doc.RootElement.GetProperty("android").GetProperty("sdk").GetString()!;
    }

    public static string Coordinate(string key)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Paths.NextRoot, "versions.json")));
        return doc.RootElement.GetProperty("android").GetProperty("coordinates").GetProperty(key).GetString()!;
    }

    public static string CoreAar() => Path.Combine(Paths.MavenCache, $"bugsee-android-{PinnedSdkVersion()}.aar");
    public static string NdkAar() => Path.Combine(Paths.MavenCache, $"bugsee-android-ndk-{PinnedSdkVersion()}.aar");
    public static string WrapperAar() => Path.Combine(Paths.MavenCache, "dotnet-wrapper.aar");

    public static string ReadEntryText(string zipPath, string entry)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        var e = zip.GetEntry(entry) ?? throw new FileNotFoundException($"{entry} not in {Path.GetFileName(zipPath)}");
        using var reader = new StreamReader(e.Open(), Encoding.UTF8);
        return reader.ReadToEnd();
    }

    public static byte[] ReadEntryBytes(string zipPath, string entry)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        var e = zip.GetEntry(entry) ?? throw new FileNotFoundException($"{entry} not in {Path.GetFileName(zipPath)}");
        using var s = e.Open();
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    /// <summary>A zip nested in a zip: the AAR's classes.jar.</summary>
    public static bool NestedZipHasEntry(string aar, string nestedEntry, string entry)
    {
        var bytes = ReadEntryBytes(aar, nestedEntry);
        using var zip = new ZipArchive(new MemoryStream(bytes));
        return zip.GetEntry(entry) != null;
    }

    /// <summary>All class bytes of the core SDK jar concatenated, to look for a constant the SDK defines.</summary>
    public static byte[] NestedZipEntryBytes()
    {
        var bytes = ReadEntryBytes(CoreAar(), "classes.jar");
        using var zip = new ZipArchive(new MemoryStream(bytes));
        using var all = new MemoryStream();
        foreach (var e in zip.Entries)
        {
            if (!e.FullName.EndsWith(".class", System.StringComparison.Ordinal)) continue;
            using var s = e.Open();
            s.CopyTo(all);
        }
        return all.ToArray();
    }

    public static byte[] NestedZipEntryBytes(string aar, string nestedEntry, string entry)
    {
        var bytes = ReadEntryBytes(aar, nestedEntry);
        using var zip = new ZipArchive(new MemoryStream(bytes));
        var e = zip.GetEntry(entry) ?? throw new FileNotFoundException(entry);
        using var s = e.Open();
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }
}
