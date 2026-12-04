using System;
using System.IO;
using System.Linq;
using Xunit;

namespace BugseePlugin.Bindings.Android.Tests;

/// <summary>
/// The managed status seeder maps BugseeStatus constant NAMES. They are pinned here against the real pinned SDK AAR and
/// against the fixture the managed tests use, so a rename in a new SDK fails this test instead of silently seeding nothing.
/// </summary>
public class AndroidStatusNamesPinTests
{
    private const string StatusClass = "com/bugsee/library/contracts/lifecycle/BugseeStatus.class";

    internal static string[] SdkConstants() => ClassFile.EnumConstantNames(
        BuildProducts.NestedZipEntryBytes(BuildProducts.CoreAar(), "classes.jar", StatusClass));

    [Fact]
    public void TheSdkEnumHasExactlyTheFourStatusesTheManagedSideMaps()
    {
        Assert.Equal(new[] { "Launched", "Launching", "Stopped", "Stopping" }, SdkConstants().OrderBy(x => x, StringComparer.Ordinal));
    }

    [Fact]
    public void TheManagedFixtureEqualsTheSdkEnum()
    {
        var fixture = Path.Combine(Paths.NextRoot, "tests", "Bugsee.Tests", "Adapters", "Android", "Fixtures", "android-names.txt");
        var names = File.ReadAllLines(fixture).Where(l => l.StartsWith("BugseeStatus ", StringComparison.Ordinal))
            .Select(l => l.Substring("BugseeStatus ".Length)).OrderBy(x => x, StringComparer.Ordinal);
        Assert.Equal(SdkConstants().OrderBy(x => x, StringComparer.Ordinal), names);
    }
}
