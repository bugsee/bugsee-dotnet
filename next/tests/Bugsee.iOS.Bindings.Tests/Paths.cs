using System;
using System.IO;
using Xunit;

namespace BugseePlugin.Bindings.iOS.Tests;

internal static class Paths
{
    /// <summary>The next/ directory (nearest ancestor holding versions.json).</summary>
    public static string NextRoot { get; } = FindNextRoot();

    public static string Binding => Path.Combine(NextRoot, "src", "Bugsee.iOS.Bindings");
    public static string Glue => Path.Combine(Binding, "glue");
    public static string Native => Path.Combine(Binding, "native");
    public static string Fixtures => Path.Combine(AppContext.BaseDirectory, "Fixtures");

    public static string BindingFile(string relative) => Path.Combine(Binding, relative);

    public static string ReadBinding(string relative) => File.ReadAllText(BindingFile(relative));

    /// <summary>First slice's Headers directory of the fetched SDK, or null when not fetched.</summary>
    public static string? SdkHeaders()
    {
        var dir = Path.Combine(Native, "Bugsee.xcframework", "ios-arm64", "Bugsee.framework", "Headers");
        return Directory.Exists(dir) ? dir : null;
    }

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
}

/// <summary>A fact that needs the fetched xcframework. Skips (visibly, with the reason) when it is absent,
/// so a plain checkout still runs every other test. CI that claims to verify the binding must fetch first.</summary>
internal sealed class NativeFactAttribute : FactAttribute
{
    public NativeFactAttribute()
    {
        if (Paths.SdkHeaders() == null)
        {
            Skip = "native/Bugsee.xcframework not fetched: run src/Bugsee.iOS.Bindings/scripts/fetch-native.sh";
        }
    }
}
