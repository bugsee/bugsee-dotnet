using System;
using System.IO;

namespace BugseePlugin.Tests;

internal static class RepoPaths
{
    /// <summary>The next/ directory: the nearest ancestor that holds versions.json.</summary>
    public static string NextRoot { get; } = Find();

    private static string Find()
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
}
