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

    // ================================================================ group 2: spans, appearance, view hierarchy, secure views

    public static IEnumerable<object[]> GroupTwoBugsee() => new[]
    {
        "startTransactionWithName:operation:", "startTransactionWithName:operation:attributes:",
        "startSpanWithOperation:description:", "getActiveSpan",
    }.Select(x => new object[] { x });

    [Theory]
    [MemberData(nameof(GroupTwoBugsee))]
    public void TheSpanEntryPointIsBoundOnBugsee(string selector)
    {
        Assert.Contains(selector, BugseeClassSelectors());
    }

    [Fact]
    public void SpansAndTransactionsAreProtocolsTheSdkImplements()
    {
        using var f = ApiModel.Fixture();
        var selectors = f.RootElement.GetProperty("selectors");
        foreach (var (name, must) in new[]
        {
            ("BGSSpan", new[] { "setName:", "setSpanDescription:", "setAttribute:value:", "setStatus:", "startChildSpanWithOperation:", "startChildSpanWithOperation:description:", "finish", "finishWithStatus:", "isFinished", "status", "spanId", "traceId", "operation", "spanDescription", "attributes" }),
            ("BGSTransaction", new[] { "name", "isSampled", "finish", "setName:" }),   // parent members are merged by the extractor
        })
        {
            var native = selectors.GetProperty(name).GetProperty("instance").EnumerateArray().Select(x => x.GetString()!).ToHashSet();
            Assert.All(must, m => Assert.Contains(m, native));
            var bound = ApiModel.Selectors(ApiModel.Types().Single(t => t.ObjcName == name)).Instance;
            Assert.Contains(name == "BGSSpan" ? "setName:" : "isSampled", bound);
        }
    }

    [Fact]
    public void TheSpanStatusEnumIsBoundFromTheHeader()
    {
        var e = ApiModel.Enums().Single(x => x.Name == "BGSSpanStatus");
        Assert.Equal(new[] { "Ok", "Error", "Timeout", "Cancelled", "DeadlineExceeded", "Unknown" }, e.Members.OrderBy(m => m.Value).Select(m => m.Key).ToArray());
    }

    /// <summary>Glue entry points added in group 2: UIKit-touching public calls (async hop, like the others) and the appearance accessors.</summary>
    public static IEnumerable<object[]> GroupTwoGlue() => new[]
    {
        "captureViewHierarchy", "addSecureView:", "removeSecureView:", "addSecureWebView:",
        "setAppearanceValue:forName:", "appearanceValueForName:", "mainSyncTimeoutSeconds", "setMainSyncTimeoutSeconds:",
    }.Select(x => new object[] { x });

    [Theory]
    [MemberData(nameof(GroupTwoGlue))]
    public void TheGlueEntryPointIsBound(string selector)
    {
        var bridge = ApiModel.Types().Single(t => t.ObjcName == "BGSNetBridge");
        var (cls, _) = ApiModel.Selectors(bridge);
        Assert.Contains(selector, cls);
    }

    [Fact]
    public void TheThemeSectionOfTheFixtureNamesTheSdksReportAndFeedbackProperties()
    {
        using var f = ApiModel.Fixture();
        var props = f.RootElement.GetProperty("theme").GetProperty("properties").EnumerateArray()
            .ToDictionary(p => p.GetProperty("name").GetString()!, p => p);
        Assert.True(props["reportTextColor"].GetProperty("type").GetString() == "UIColor" && !props["reportTextColor"].GetProperty("readonly").GetBoolean());
        Assert.True(props["reportSummaryPlaceholder"].GetProperty("type").GetString() == "NSString");
        Assert.True(props["reportSendButtonColor"].GetProperty("deprecated").GetBoolean(), "deprecated 'not applied' colours are flagged");
        Assert.True(props["mainBugseeColor"].GetProperty("readonly").GetBoolean());
        // the glue accepts a name only when it starts with report or feedback: no writable, non-deprecated colour or string may sit outside that
        var outside = props.Values.Where(p => !p.GetProperty("readonly").GetBoolean() && !p.GetProperty("deprecated").GetBoolean())
            .Where(p => p.GetProperty("type").GetString() is "UIColor" or "NSString")
            .Select(p => p.GetProperty("name").GetString()!)
            .Where(n => !n.StartsWith("report", StringComparison.Ordinal) && !n.StartsWith("feedback", StringComparison.Ordinal)).ToList();
        Assert.True(outside.Count == 0, "the glue would reject: " + string.Join(", ", outside));
        Assert.True(props.Values.Count(p => p.GetProperty("name").GetString()!.StartsWith("feedback", StringComparison.Ordinal)) >= 10);
    }

    [Fact]
    public void TheDocListsEveryGlueEntryPoint()
    {
        var rows = DocSection("Glue members of `BGSNetBridge`").Where(l => l.StartsWith("| `")).ToList();
        var documented = rows.Select(l => Regex.Match(l, @"^\| `([^`]+)`").Groups[1].Value).OrderBy(x => x, StringComparer.Ordinal).ToList();
        var bridge = ApiModel.Types().Single(t => t.ObjcName == "BGSNetBridge");
        Assert.Equal(ApiModel.Selectors(bridge).Class.OrderBy(x => x, StringComparer.Ordinal), documented);
    }

    [Fact]
    public void TheDocListsTheSpanProtocols()
    {
        var types = DocSection("Bound types").Where(l => l.StartsWith("| `")).Select(l => Regex.Match(l, @"^\| `([^`]+)`").Groups[1].Value).ToList();
        Assert.Contains("BGSSpan", types);
        Assert.Contains("BGSTransaction", types);
    }
}
