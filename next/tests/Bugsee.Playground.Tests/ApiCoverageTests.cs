using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

public class ApiCoverageTests
{
    private static readonly HashSet<string> Keys = ApiCoverage.Entries.Select(e => e.Api).ToHashSet(StringComparer.Ordinal);

    [Fact]
    public void Every_public_type_has_a_coverage_entry()
    {
        var missing = PublicSurface.TypeKeys.Where(t => !Keys.Contains(t) && !Keys.Contains(t + ".*")).ToArray();
        Assert.True(missing.Length == 0, "Public types without a coverage entry:\n" + string.Join("\n", missing));
    }

    [Fact]
    public void Every_public_member_has_a_coverage_entry_or_its_type_has_a_wildcard()
    {
        var missing = PublicSurface.MemberKeys.Where(m => !Keys.Contains(m) && !Keys.Contains(m.Substring(0, m.LastIndexOf('.')) + ".*")).ToArray();
        Assert.True(missing.Length == 0, $"{missing.Length} public members without a coverage entry:\n" + string.Join("\n", missing));
    }

    [Fact]
    public void There_are_no_duplicate_entries()
    {
        var dupes = ApiCoverage.Entries.GroupBy(e => e.Api).Where(g => g.Count() > 1).Select(g => g.Key).ToArray();
        Assert.True(dupes.Length == 0, "Duplicate entries:\n" + string.Join("\n", dupes));
    }

    [Fact]
    public void There_are_no_stale_entries_for_an_API_that_no_longer_exists()
    {
        var types = PublicSurface.TypeKeys.ToHashSet(StringComparer.Ordinal);
        var members = PublicSurface.MemberKeys.ToHashSet(StringComparer.Ordinal);
        var stale = ApiCoverage.Entries.Select(e => e.Api)
            .Where(a => a.EndsWith(".*") ? !types.Contains(a.Substring(0, a.Length - 2)) : !types.Contains(a) && !members.Contains(a))
            .ToArray();
        Assert.True(stale.Length == 0, "Entries for APIs that do not exist:\n" + string.Join("\n", stale));
    }

    [Fact]
    public void Every_entry_names_an_action_id_that_is_well_formed()
    {
        foreach (var e in ApiCoverage.Entries)
        {
            Assert.Matches(@"^[a-z][a-z0-9]*(\.[a-z0-9-]+)+$", e.ActionId);
            Assert.True(Enum.IsDefined(e.Screen));
        }
    }

    [Fact]
    public void The_surface_found_by_reflection_is_not_trivially_empty()
    {
        Assert.Contains("IBugsee", PublicSurface.TypeKeys);
        Assert.Contains("IBugsee.Launch", PublicSurface.MemberKeys);
        Assert.Contains("BugseeLaunchOptions.Endpoint", PublicSurface.MemberKeys);
        Assert.True(PublicSurface.MemberKeys.Count > 300);
    }
}
