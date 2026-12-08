using System.IO;
using Xunit;

namespace BugseePlugin.Tests.Facade.Data;

/// <summary>P3-owned guard: the iOS facade seams forward customer-facing public API and must never touch the wrapper's own exchange channel.</summary>
public class FacadeSeamsChannelGuardTests
{
    [Fact]
    public void TheIosFacadeSeamsNeverTouchTheWrapperChannel()
    {
        var facade = Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Platforms", "iOS", "Facade");
        var files = Directory.GetFiles(facade, "*.cs", SearchOption.AllDirectories);
        Assert.NotEmpty(files);
        foreach (var file in files)
            Assert.DoesNotContain("BGSWrapperChannel", File.ReadAllText(file));
    }
}
