using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace BugseePlugin.Bindings.iOS.Tests;

/// <summary>ApiDefinition / StructsAndEnums against the values extracted from the pinned SDK
/// (native-surface.json), and against docs/binding-surface.md (workbook 8.5, 9.6).</summary>
public class BindingSurfaceTests
{
    // Glue types are ours: their selectors are checked against glue/include/BGSNetBridge.h instead.
    private static readonly HashSet<string> GlueObjcNames = new() { "BGSNetBridge", "BGSNetWrapperDelegate" };

    private static string[] Doc(string section)
    {
        var text = Paths.ReadBinding("docs/binding-surface.md");
        var m = Regex.Match(text, "^## " + Regex.Escape(section) + @"\s*$(?<body>.*?)(?=^## |\z)", RegexOptions.Multiline | RegexOptions.Singleline);
        Assert.True(m.Success, "section missing from binding-surface.md: " + section);
        return m.Groups["body"].Value.Split('\n');
    }

    private static void NoneMissing(string what, IEnumerable<string> offenders)
    {
        var list = offenders.ToList();
        Assert.True(list.Count == 0, what + ": " + string.Join(", ", list));
    }

    private static List<string> FirstColumn(string section) =>
        Doc(section).Where(l => l.StartsWith("| `"))
            .Select(l => Regex.Match(l, @"^\| `([^`]+)`").Groups[1].Value).ToList();

    // ---- enums

    public static IEnumerable<object[]> EnumNames()
    {
        using var f = ApiModel.Fixture();
        return f.RootElement.GetProperty("enums").EnumerateObject().Select(e => new object[] { e.Name }).ToList();
    }

    [Theory]
    [MemberData(nameof(EnumNames))]
    public void EveryEnumValueEqualsTheSdkHeader(string name)
    {
        using var f = ApiModel.Fixture();
        var native = f.RootElement.GetProperty("enums").GetProperty(name);
        var ours = ApiModel.Enums().Single(e => e.Name == name);

        Assert.True(ours.IsNative, name + " must be [Native] (NSInteger/NSUInteger)");
        Assert.Equal(native.GetProperty("underlying").GetString() == "NSInteger" ? "long" : "ulong", ours.Underlying);
        Assert.Equal(native.GetProperty("underlying").GetString() == "NS_OPTIONS" ? true : name == "BugseeCrashSignals", ours.IsFlags);

        var header = native.GetProperty("values").EnumerateObject().ToDictionary(v => v.Name, v => v.Value.GetInt64());
        Assert.Equal(header.Count, ours.Members.Count);
        foreach (var (member, value) in ours.Members)
        {
            // C# member "Abrt" <-> ObjC "BugseeCrashSignalABRT": same value, name ends with the C# name.
            var match = header.Where(h => h.Key.EndsWith(member, StringComparison.OrdinalIgnoreCase)).ToList();
            Assert.True(match.Count >= 1, $"{name}.{member} has no counterpart in the header");
            Assert.Contains(match, h => h.Value == value);
        }
        Assert.Equal(header.Values.OrderBy(v => v), ours.Members.Values.OrderBy(v => v));
    }

    [Fact]
    public void NoEnumIsBoundThatTheFixtureDoesNotCover()
    {
        using var f = ApiModel.Fixture();
        var covered = f.RootElement.GetProperty("enums").EnumerateObject().Select(e => e.Name).ToHashSet();
        Assert.Equal(covered.OrderBy(x => x), ApiModel.Enums().Select(e => e.Name).OrderBy(x => x));
    }

    // ---- selectors

    [Fact]
    public void EveryBoundSdkSelectorIsDeclaredByTheHeaders()
    {
        using var f = ApiModel.Fixture();
        var selectors = f.RootElement.GetProperty("selectors");
        var checkedTypes = 0;
        foreach (var type in ApiModel.Types().Where(t => !GlueObjcNames.Contains(t.ObjcName) && t.CSharpName != "BugseeOptionKeys"))
        {
            Assert.True(selectors.TryGetProperty(type.ObjcName, out var native), $"{type.ObjcName} is bound but not in native-surface.json");
            var (cls, inst) = ApiModel.Selectors(type);
            var nativeClass = native.GetProperty("class").EnumerateArray().Select(x => x.GetString()!).ToHashSet();
            var nativeInstance = native.GetProperty("instance").EnumerateArray().Select(x => x.GetString()!).ToHashSet();
            foreach (var s in cls) Assert.True(nativeClass.Contains(s), $"{type.ObjcName}: +{s} is not in the SDK headers");
            foreach (var s in inst) Assert.True(nativeInstance.Contains(s), $"{type.ObjcName}: -{s} is not in the SDK headers");
            checkedTypes++;
        }
        Assert.True(checkedTypes >= 12);
    }

    [Fact]
    public void ProtocolsTheSdkImplementsHaveNoMembersTheSdkLacks()
    {
        // A selector the SDK does not implement would throw at run time on the device. The same check as above, but
        // it names the failure for the highest-risk types (the SPI) so a re-pin that moves one is obvious.
        using var f = ApiModel.Fixture();
        var selectors = f.RootElement.GetProperty("selectors");
        foreach (var name in new[] { "BGSWrapperChannel", "BGSReportContract", "BGSAttachmentContract" })
        {
            var type = ApiModel.Types().Single(t => t.ObjcName == name);
            var (_, inst) = ApiModel.Selectors(type);
            var native = selectors.GetProperty(name).GetProperty("instance").EnumerateArray().Select(x => x.GetString()).ToHashSet();
            NoneMissing(name, inst.Where(s => !native.Contains(s)));
        }
    }

    [Fact]
    public void GlueSelectorsMatchTheGlueHeader()
    {
        var header = ObjcSource.ReadGlue("include/BGSNetBridge.h");
        foreach (var (objc, scope, protocol) in new[] { ("BGSNetBridge", "interface", false), ("BGSNetWrapperDelegate", "protocol", true) })
        {
            var m = Regex.Match(header, "@" + scope + @"\s+" + objc + @"\b.*?@end", RegexOptions.Singleline);
            Assert.True(m.Success, objc + " not in glue header");
            var declared = new HashSet<string>();
            foreach (Match d in Regex.Matches(m.Value, @"^\s*([+-])\s*\([^)]*(?:\([^)]*\)[^)]*)*\)\s*([^;]+);", RegexOptions.Multiline))
            {
                var parts = Regex.Matches(d.Groups[2].Value, @"(\w+)\s*:\s*\(").Select(x => x.Groups[1].Value + ":").ToList();
                declared.Add(parts.Count > 0 ? string.Concat(parts) : d.Groups[2].Value.Trim().Split(' ')[0]);
            }
            foreach (Match p in Regex.Matches(m.Value, @"@property\((?<attrs>class[^)]*)\)[^;]*?(?<name>\w+);"))
            {
                var name = p.Groups["name"].Value;
                declared.Add(name);
                if (!p.Groups["attrs"].Value.Contains("readonly")) declared.Add("set" + char.ToUpperInvariant(name[0]) + name.Substring(1) + ":");
            }

            var ours = ApiModel.Selectors(ApiModel.Types().Single(t => t.ObjcName == objc));
            var union = ours.Class.Concat(ours.Instance).ToHashSet();
            NoneMissing(objc + " (bound, not declared)", union.Where(s => !declared.Contains(s)));
            NoneMissing(objc + " (declared, not bound)", declared.Where(s => !union.Contains(s))); // everything the glue declares is bound
            _ = protocol;
        }
    }

    // ---- option keys, lifecycle names

    [Fact]
    public void OptionKeyFieldsAreExactlyTheKeysTheHeaderExports()
    {
        using var f = ApiModel.Fixture();
        var native = f.RootElement.GetProperty("optionKeys").EnumerateArray().Select(x => x.GetString()!).OrderBy(x => x).ToList();
        var bound = ApiModel.Types().Single(t => t.CSharpName == "BugseeOptionKeys").Fields.OrderBy(x => x).ToList();
        Assert.Equal(native, bound);
        Assert.True(bound.Count >= 60);
        // ... and every value is known from the source, so a rename in the SDK cannot hide behind a stale Field.
        var values = f.RootElement.GetProperty("optionKeyValues");
        Assert.All(bound, k => Assert.StartsWith("com.bugsee.option.", values.GetProperty(k).GetString()));
    }

    [Fact]
    public void CrashSignalsOptionIsBoundAndTheHiddenEncryptionKeyIsNot()
    {
        var keys = ApiModel.Types().Single(t => t.CSharpName == "BugseeOptionKeys").Fields;
        Assert.Contains("BugseeOptionCaptureCrashSignals", keys);
        Assert.DoesNotContain("BugseeOptionConfigDataEncryption", keys);
        using var f = ApiModel.Fixture();
        Assert.Equal("com.bugsee.option.capture.crash-signals", f.RootElement.GetProperty("optionKeyValues").GetProperty("BugseeOptionCaptureCrashSignals").GetString());
    }

    [Fact]
    public void LifecycleEventConstantsEqualTheSdkNames()
    {
        using var f = ApiModel.Fixture();
        var prefix = f.RootElement.GetProperty("lifecycleEventPrefix").GetString();
        var generated = Paths.ReadBinding("LifecycleEvents.g.cs");
        Assert.Contains($"public const string Prefix = \"{prefix}\";", generated);
        var events = f.RootElement.GetProperty("lifecycleEvents").EnumerateObject().ToList();
        Assert.Equal(16, events.Count);
        foreach (var e in events)
        {
            var name = e.Name.Substring("BGSLifecycleEvent".Length);
            Assert.Contains($"public const string {name} = \"{e.Value.GetString()}\";", generated);
        }
    }

    // ---- docs/binding-surface.md

    [Fact]
    public void BindingSurfaceDocListsExactlyTheBoundTypes()
    {
        var documented = FirstColumn("Bound types").OrderBy(x => x).ToList();
        var bound = ApiModel.Types().Select(t => t.CSharpName).OrderBy(x => x).ToList();
        Assert.Equal(bound, documented);

        // ObjC name column agrees with the definition.
        foreach (var row in Doc("Bound types").Where(l => l.StartsWith("| `")))
        {
            var cells = row.Split('|', StringSplitOptions.TrimEntries);
            var type = ApiModel.Types().Single(t => t.CSharpName == cells[1].Trim('`'));
            Assert.Equal(type.CSharpName == "BugseeOptionKeys" ? "(constants)" : type.ObjcName, cells[2].Trim('`'));
            Assert.True(cells[4].Length > 20, type.CSharpName + " has no real justification");
        }
    }

    [Fact]
    public void BindingSurfaceDocListsExactlyTheBlockTypes()
    {
        Assert.Equal(ApiModel.Delegates().Keys.OrderBy(x => x), FirstColumn("Block types").OrderBy(x => x));
    }

    [Fact]
    public void EveryBoundTypeIsInternal()
    {
        Assert.All(ApiModel.Types(), t => Assert.True(t.IsInternal, t.CSharpName + " must be [Internal]"));
        Assert.All(ApiModel.Delegates(), d => Assert.True(d.Value, d.Key + " must be [Internal]"));
        Assert.DoesNotContain("public enum", Paths.ReadBinding("StructsAndEnums.cs"));
    }

    [Fact]
    public void NothingListedAsNotBoundIsBound()
    {
        var notBound = string.Join("\n", Doc("Deliberately not bound"));
        var types = ApiModel.Types();
        // Glue selectors (BGSNetBridge.stop: ...) are ours and legitimately named like the SDK's; only SDK types are checked.
        var exports = types.Where(t => !GlueObjcNames.Contains(t.ObjcName)).SelectMany(t => t.Members.Select(m => m.Selector)).ToList();
        var names = types.SelectMany(t => new[] { t.CSharpName, t.ObjcName }).ToHashSet();

        // The doc must really say it, and the definition must really lack it.
        foreach (var name in new[] { "BGSBugseeWrapper", "BugseeWrapper", "BGSExtension", "BGSReportHandler", "BGSNetworkEventContract",
                                     "BugseeOptions", "BugseeReportHandler", "BugseeOptionConfigDataEncryption", "BugseeFeedback" })
        {
            Assert.Contains("`" + name + "`", notBound);
            Assert.DoesNotContain(name, names);
        }
        foreach (var selector in new[] { "setWrapper:", "registerExt:", "createNetworkEventWithTimestamp:stage:eventId:mechanism:method:",
                                         "launchWithToken:", "launchWithToken:options:started:", "stop:", "showReportDialog",
                                         "deleteCollectedDataOnDevice:", "setReportHandler:", "log:level:requiresFiltering:" })
        {
            Assert.DoesNotContain(exports, e => e == selector);
        }
        // The wrapper's own submit paths on the Bugsee class stay unbound (the channel carries them). The customer-facing
        // log:level: and addBreadcrumb: forwards are bound for the facade (FacadeAdditionsTests).
        var bugsee = types.Single(t => t.ObjcName == "Bugsee");
        Assert.DoesNotContain(bugsee.Members, m => m.Selector.StartsWith("addNetworkEvent") || m.Selector.EndsWith("requiresFiltering:"));
        Assert.DoesNotContain(types.Single(t => t.ObjcName == "BGSBugseeExchangeFactory").Members, m => m.Selector.StartsWith("createNetworkEvent"));
    }

    // ---- freshness (needs the fetched SDK)

    [NativeFact]
    public void FixtureEqualsWhatTheFetchedHeadersSayNow()
    {
        var headers = Paths.SdkHeaders()!;
        var psi = new ProcessStartInfo("python3") { RedirectStandardOutput = true, RedirectStandardError = true };
        psi.ArgumentList.Add("-I");
        psi.ArgumentList.Add(Paths.BindingFile("scripts/extract-surface.py"));
        psi.ArgumentList.Add("--headers");
        psi.ArgumentList.Add(headers);
        psi.ArgumentList.Add("--headers-json");
        using var p = Process.Start(psi)!;
        var stdout = p.StandardOutput.ReadToEnd();
        var stderr = p.StandardError.ReadToEnd();
        p.WaitForExit();
        Assert.True(p.ExitCode == 0, "extract-surface.py failed: " + stderr);

        using var now = JsonDocument.Parse(stdout);
        using var fixture = ApiModel.Fixture();
        foreach (var section in new[] { "headers", "enums", "optionKeys", "lifecycleEventPrefix", "lifecycleEvents", "selectors", "theme" })
        {
            Assert.Equal(Canonical(now.RootElement.GetProperty(section)), Canonical(fixture.RootElement.GetProperty(section)));
        }
    }

    [NativeFact]
    public void EveryBoundOptionKeyIsAnExportedSymbolOfTheFetchedBinary()
    {
        var binary = Path.Combine(Paths.Native, "Bugsee.xcframework", "ios-arm64", "Bugsee.framework", "Bugsee");
        var psi = new ProcessStartInfo("nm") { RedirectStandardOutput = true, RedirectStandardError = true };
        psi.ArgumentList.Add("-gU");
        psi.ArgumentList.Add(binary);
        using var p = Process.Start(psi)!;
        var exported = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        Assert.Equal(0, p.ExitCode);
        foreach (var key in ApiModel.Types().Single(t => t.CSharpName == "BugseeOptionKeys").Fields)
        {
            Assert.Contains(" _" + key + "\n", exported);
        }
    }

    private static string Canonical(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.Object => "{" + string.Join(",", e.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal).Select(p => "\"" + p.Name + "\":" + Canonical(p.Value))) + "}",
        JsonValueKind.Array => "[" + string.Join(",", e.EnumerateArray().Select(Canonical)) + "]",
        _ => e.GetRawText(),
    };
}
