using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

/// <summary>Every action id of the coverage table is implemented by a real <see cref="ActionDescriptor"/>.</summary>
public class ActionCoverageTests
{
    // Setup and Home map API members to controls (fields, switches, status rows), not to buttons with descriptors.
    private static readonly PlaygroundScreen[] ControlScreens = { PlaygroundScreen.Setup, PlaygroundScreen.Home, PlaygroundScreen.Shop };

    private static bool BelongsTo(string id, string baseId) => id == baseId || id.StartsWith(baseId + ".", StringComparison.Ordinal);

    private static IEnumerable<ApiCoverageEntry> All => ApiCoverage.Entries.Concat(ApiCoverage.ExtraEntries);

    [Fact]
    public void The_missing_rows_are_in_the_table()
    {
        var ids = ApiCoverage.ExtraEntries.Select(e => e.ActionId).ToHashSet();
        foreach (var id in new[] { "errors.notify", "privacy.hierarchy.capture", "privacy.secure.attached", "privacy.secure.native-view", "privacy.secure.native-view.remove",
                     "privacy.secure.webview", "privacy.secure.activity" })
        {
            Assert.Contains(id, ids);
        }
        Assert.Contains(ApiCoverage.Entries, e => e.ActionId == "reports.view-hierarchy.provider");
    }

    [Fact]
    public void Every_action_id_of_the_table_is_implemented_by_a_descriptor()
    {
        var descriptors = ActionIndex.All.Select(a => a.Id).ToArray();
        var missing = All.Where(e => !ControlScreens.Contains(e.Screen)).Select(e => e.ActionId).Distinct()
            .Where(id => !descriptors.Any(d => BelongsTo(d, id))).ToArray();
        Assert.True(missing.Length == 0, "Coverage ids with no ActionDescriptor:\n" + string.Join("\n", missing));
    }

    [Fact]
    public void Descriptor_ids_are_unique_across_every_catalog()
    {
        var dupes = ActionIndex.All.GroupBy(a => a.Id).Where(g => g.Count() > 1).Select(g => g.Key).ToArray();
        Assert.True(dupes.Length == 0, "Duplicate ids:\n" + string.Join("\n", dupes));
    }

    [Fact]
    public void Extra_entries_use_well_formed_ids_and_do_not_repeat_a_pair()
    {
        Assert.All(ApiCoverage.ExtraEntries, e => Assert.Matches(@"^[a-z][a-z0-9]*(\.[a-z0-9-]+)+$", e.ActionId));
        Assert.Equal(ApiCoverage.ExtraEntries.Count, ApiCoverage.ExtraEntries.Select(e => (e.Api, e.ActionId)).Distinct().Count());
    }
}

public class ViewHierarchyProviderDemoTests
{
    [Fact]
    public void The_demo_provider_describes_one_window_with_a_page_and_views_without_text()
    {
        var p = new DemoViewHierarchyProvider();
        Assert.Equal("playground", p.Framework);
        var roots = p.GetRoots();
        var window = Assert.Single(roots);
        Assert.Equal(BugseePlugin.BugseeViewNodeKind.Window, window.Kind);
        var page = Assert.Single(window.Children);
        Assert.Equal(BugseePlugin.BugseeViewNodeKind.Page, page.Kind);
        Assert.NotEmpty(page.Children);
        Assert.Contains(page.Children, c => c.IsSecureBoundary);
        Assert.All(page.Children, c => Assert.True(c.IsVisible && c.Opacity > 0.001));
    }

    [Fact]
    public void The_reports_catalog_has_the_provider_actions()
    {
        Assert.Contains(ReportsActions.All, a => a.Id == "reports.view-hierarchy.provider" && a.CallText.Contains("SetViewHierarchyProvider"));
        Assert.Contains(ReportsActions.All, a => a.Id == "reports.view-hierarchy.provider.off" && a.CallText.Contains("SetViewHierarchyProvider(null)"));
    }
}
