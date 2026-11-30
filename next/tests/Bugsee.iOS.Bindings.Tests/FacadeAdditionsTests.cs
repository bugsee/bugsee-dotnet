using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BugseePlugin.Bindings.iOS.Tests;

/// <summary>
/// P1 (facade plan section 2): the public-API members the customer-facing facade forwards to, which the wrapper-only
/// binding left out, and the glue entry points that need a hop. Selectors are checked against the pinned headers by
/// BindingSurfaceTests.EveryBoundSdkSelectorIsDeclaredByTheHeaders; this file says WHICH ones must be bound.
/// </summary>
public class FacadeAdditionsTests
{
    private static HashSet<string> BugseeClassSelectors() =>
        ApiModel.Selectors(ApiModel.Types().Single(t => t.ObjcName == "Bugsee")).Class;

    /// <summary>Group 1: what P2 (launch/options), P5 (exceptions) and P3 (event/trace/notify/log/breadcrumb/blackout) need first.</summary>
    public static IEnumerable<object[]> GroupOne() => new[]
    {
        "event:params:", "trace:value:",
        "notifyWithTitle:", "notifyWithTitle:body:", "notifyWithTitle:body:severity:",
        "notifyWithTitle:body:severity:fields:", "notifyWithTitle:body:severity:fields:urgent:",
        "log:level:", "addBreadcrumb:",
        "logException:reason:domain:skipFrames:completion:", "logUnhandledException:reason:completion:",
        "startBlackout", "endBlackout", "isBlackout",
        "getLaunchOptions", "getHostLaunchOptions",
    }.Select(s => new object[] { s });

    [Theory]
    [MemberData(nameof(GroupOne))]
    public void TheCustomerFacingMemberIsBoundOnBugsee(string selector)
    {
        Assert.Contains(selector, BugseeClassSelectors());
    }

    [Fact]
    public void TheWrapperOnlyPublicSubmitPathsStayUnbound()
    {
        var bound = BugseeClassSelectors();
        // The wrapper's own data goes through the channel (README, two layers); only the customer's calls are public forwards.
        Assert.DoesNotContain("log:level:requiresFiltering:", bound);
        Assert.DoesNotContain("addBreadcrumb:requiresFiltering:", bound);
        Assert.DoesNotContain(bound, s => s.StartsWith("addNetworkEvent", StringComparison.Ordinal));
    }

    [Fact]
    public void RelaunchIsAGlueEntryPointSoItGetsWrapperInfoAndTheHop()
    {
        var bridge = ApiModel.Types().Single(t => t.ObjcName == "BGSNetBridge");
        Assert.Contains("relaunchWithOptions:crashSignals:started:", ApiModel.Selectors(bridge).Class);
        // never a direct SDK binding: the plain +relaunch... selectors would skip wrapper_info
        Assert.DoesNotContain(BugseeClassSelectors(), s => s.StartsWith("relaunch", StringComparison.Ordinal));
    }

    // ---- docs/binding-surface.md lists every selector bound on Bugsee, with the plan row it serves

    private static string[] DocSection(string name)
    {
        var text = Paths.ReadBinding("docs/binding-surface.md");
        var m = Regex.Match(text, "^## " + Regex.Escape(name) + @"\s*$(?<body>.*?)(?=^## |\z)", RegexOptions.Multiline | RegexOptions.Singleline);
        Assert.True(m.Success, "section missing from binding-surface.md: " + name);
        return m.Groups["body"].Value.Split('\n');
    }

    [Fact]
    public void TheDocListsExactlyTheSelectorsBoundOnBugsee()
    {
        var rows = DocSection("Bound members of `Bugsee`").Where(l => l.StartsWith("| `")).ToList();
        var documented = rows.Select(l => Regex.Match(l, @"^\| `([^`]+)`").Groups[1].Value).OrderBy(x => x, StringComparer.Ordinal).ToList();
        Assert.Equal(BugseeClassSelectors().OrderBy(x => x, StringComparer.Ordinal), documented);
        Assert.All(rows, r =>
        {
            var cells = r.Split('|', StringSplitOptions.TrimEntries);
            Assert.True(cells[3].Length > 5, "plan row missing: " + r);
            Assert.True(cells[4].Length > 15, "reason too short: " + r);
        });
    }

    [Fact]
    public void TheDocNoLongerClaimsThePublicLogBreadcrumbBlackoutEventAndExceptionCallsAreUnbound()
    {
        var notBound = string.Join("\n", DocSection("Deliberately not bound"));
        Assert.DoesNotContain("Blackout", notBound);
        Assert.DoesNotContain("`trace`/`event`", notBound);
        Assert.DoesNotContain("`logException...`", notBound);
        Assert.DoesNotContain("Logging (`+log:...`)", notBound);
        // what stays unbound is still said, precisely
        Assert.Contains("`+log:level:requiresFiltering:`", notBound);
        Assert.Contains("`+addNetworkEvent:`", notBound);
    }
}
