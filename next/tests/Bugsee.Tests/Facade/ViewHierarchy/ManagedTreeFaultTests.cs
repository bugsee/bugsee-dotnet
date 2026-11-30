using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using BugseePlugin.Internal.Facade.ViewHierarchy;
using Xunit;
using static BugseePlugin.Tests.Facade.ViewHierarchy.WalkHarness;

namespace BugseePlugin.Tests.Facade.ViewHierarchy;

/// <summary>
/// Design 8.1 "Never throws": every IBugseeViewNode member is read under its own guard, so a member that throws costs only
/// what it describes, in the safe direction. Nothing a failure says ever reaches the payload.
/// </summary>
public class ManagedTreeFaultTests
{
    private static readonly string[] AllMembers =
    {
        "Kind", "TypeName", "BaseTypeName", "AutomationId", "StyleId", "IsVisible", "Opacity", "IsEnabled",
        "InputTransparent", "ZIndex", "IsSecureBoundary", "Content", "PlatformHandle", "Children",
    };

    public static TheoryData<string> Members => new(AllMembers);

    private static List<JsonElement> Kids(string? json) => Subitems(Subitems(Parse(json)).Single()).ToList();

    private static string[] Names(IEnumerable<JsonElement> nodes) => nodes.Select(n => n.GetProperty("class_name").GetString()!).ToArray();

    [Theory]
    [MemberData(nameof(Members))]
    public void AMemberThatThrowsNeverEscapesAndNeverLeaksItsText(string member)
    {
        var h = new WalkHarness();
        var broken = new FakeNode("Broken") { Automation = "id", Style = "name" }.ThrowOn(member).Add(new FakeNode("Child"));
        var json = h.Run(WalkHarness.Window(new FakeNode("Before"), broken, new FakeNode("After")));
        Assert.NotNull(json);
        Assert.DoesNotContain("SECRET", json);
        var names = Names(Kids(json));
        Assert.Equal("Before", names.First());
        Assert.Equal("After", names.Last());
    }

    [Theory]
    [InlineData("IsVisible")]
    [InlineData("Opacity")]
    [InlineData("Kind")]
    public void AnUnreadableVisibilityOrKindDropsTheNodeAndItsSubtree(string member)
    {
        var h = new WalkHarness();
        var broken = new FakeNode("Broken").ThrowOn(member).Add(new FakeNode("Child"));
        Assert.Equal(new[] { "Kept" }, Names(Kids(h.Run(WalkHarness.Window(broken, new FakeNode("Kept"))))));
    }

    [Theory]
    [InlineData("AutomationId", "automation_id")]
    [InlineData("StyleId", "name")]
    public void AnUnreadableIdentifierIsJustOmitted(string member, string key)
    {
        var h = new WalkHarness();
        var n = Kids(h.Run(WalkHarness.Window(new FakeNode("A") { Automation = "id", Style = "name" }.ThrowOn(member)))).Single();
        Assert.Null(Opt(n, key));
        Assert.Equal(1, new[] { Opt(n, "automation_id"), Opt(n, "name") }.Count(v => v != null)); // only the other one is left
    }

    [Fact]
    public void AnUnreadableTypeNameIsReportedAsUnknownAndTheNodeKeepsItsGeometry()
    {
        var h = new WalkHarness();
        var n = Kids(h.Run(WalkHarness.Window(new FakeNode("A").ThrowOn("TypeName").At(1, 2, 3, 4)))).Single();
        Assert.Equal("Unknown", n.GetProperty("class_name").GetString());
        Assert.Equal("[1,2,3,4]", n.GetProperty("bounds").GetRawText());
    }

    [Fact]
    public void AnUnreadableBaseTypeNameJustHasNoBaseClassName()
    {
        var h = new WalkHarness();
        var n = Kids(h.Run(WalkHarness.Window(new FakeNode("A") { BaseType = "X.Y" }.ThrowOn("BaseTypeName")))).Single();
        Assert.False(n.TryGetProperty("base_class_name", out _));
    }

    [Fact]
    public void UnreadableEnabledInputZIndexAndContentFallBackToTheirDefaults()
    {
        var h = new WalkHarness();
        var inner = new FakeNode("Inner");
        var n = Kids(h.Run(WalkHarness.Window(new FakeNode("A") { Enabled = false, InputTransparentValue = true, Z = 4, ContentValue = BugseeViewContentKind.Web }
            .ThrowOn("IsEnabled", "InputTransparent", "ZIndex", "Content").Add(inner)))).Single();
        Assert.Null(Opt(n, "enabled"));
        Assert.Null(Opt(n, "input_transparent"));
        Assert.Null(Opt(n, "z_index"));
        Assert.Null(Opt(n, "content_kind"));
        Assert.Single(Subitems(n)); // content unknown means ordinary: its children are walked
    }

    [Fact]
    public void AnUnreadablePlatformHandleMeansNoViewSoAnOrdinaryNodeIsDroppedButACompositeStays()
    {
        var h = new WalkHarness();
        var ordinary = new FakeNode("Ordinary").ThrowOn("PlatformHandle");
        var composite = new FakeNode("Shell", BugseeViewNodeKind.Composite).ThrowOn("PlatformHandle").Add(new FakeNode("InShell"));
        Assert.Equal(new[] { "Shell" }, Names(Kids(h.Run(WalkHarness.Window(ordinary, composite)))));
    }

    [Fact]
    public void AnUnreadableChildListLeavesTheNodeAsAMarkedLeaf()
    {
        var h = new WalkHarness();
        var root = Parse(h.Run(WalkHarness.Window(new FakeNode("Broken").ThrowOn("Children"))));
        var n = Subitems(Subitems(root).Single()).Single();
        Assert.False(n.TryGetProperty("subitems", out _));
        Assert.True(n.GetProperty("truncated").GetBoolean());
        Assert.Equal("True", Opt(root, "truncated"));
    }

    [Fact]
    public void ANullChildIsSkipped()
    {
        var h = new WalkHarness();
        var parent = new FakeNode("P") { ChildrenOverride = () => new IBugseeViewNode[] { null!, new FakeNode("Ok") } };
        Assert.Equal(new[] { "P", "Ok" }, All(Parse(h.Run(WalkHarness.Window(parent)))).Skip(2).Select(n => n.GetProperty("class_name").GetString()!).ToArray());
    }

    [Fact]
    public void EveryMemberOfEveryNodeThrowingStillAnswersWithoutEscaping()
    {
        var h = new WalkHarness();
        var all = new FakeNode("All").ThrowOn(AllMembers).Add(new FakeNode("Child"));
        var json = h.Run(WalkHarness.Window(all));
        Assert.DoesNotContain("SECRET", json ?? "");
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ANonFiniteOpacityIsHiddenBecauseItCannotBeWritten(double opacity)
    {
        var h = new WalkHarness();
        Assert.Equal(new[] { "Kept" }, Names(Kids(h.Run(WalkHarness.Window(new FakeNode("Odd") { OpacityValue = opacity }, new FakeNode("Kept"))))));
    }

    [Theory]
    [InlineData("com.microsoft.maui.platform.ContentViewGroup", true)]
    [InlineData("UIKit.UIView", true)]
    [InlineData("Outer$Inner", true)]
    [InlineData("has space", false)]
    [InlineData("<script>", false)]
    [InlineData("", false)]
    public void ANativeClassIsEmittedOnlyWhenItLooksLikeAClassName(string nativeClass, bool kept)
    {
        var h = new WalkHarness();
        var n = Kids(h.Run(WalkHarness.Window(new FakeNode("A") { NativeClassValue = nativeClass }))).Single();
        Assert.Equal(kept ? nativeClass : null, Opt(n, "native_class"));
    }

    [Fact]
    public void ANativeClassWithALoneSurrogateIsOmittedAndTheJsonStaysValid()
    {
        var h = new WalkHarness();
        var n = Kids(h.Run(WalkHarness.Window(new FakeNode("A") { NativeClassValue = "Bad" + '\ud800' }))).Single();
        Assert.Null(Opt(n, "native_class"));
    }

    [Theory]
    [InlineData("maui", "9.0.120", "maui", "9.0.120")]
    [InlineData("Has Space", "9.0", null, "9.0")]
    [InlineData("maui", "a b", "maui", null)]
    [InlineData("maui", "", "maui", null)]
    public void ProviderFactsAreEmittedOnlyWhenTheyLookLikeNamesAndVersions(string framework, string version, string? expectedFramework, string? expectedVersion)
    {
        var h = new WalkHarness();
        var root = Parse(h.Run(new FakeProvider(WalkHarness.Window()) { Framework = framework, FrameworkVersion = version }));
        Assert.Equal(expectedFramework, Opt(root, "framework"));
        Assert.Equal(expectedVersion, Opt(root, "framework_version"));
    }

    [Fact]
    public void ARootListThatThrowsAnswersNull()
    {
        var h = new WalkHarness();
        Assert.Null(h.Run(new FakeProvider(WalkHarness.Window()) { ThrowOnRoots = true }));
    }

    [Fact]
    public void AProviderFactThatCannotBeReadIsLeftOutNotFatal()
    {
        var h = new WalkHarness();
        var p = new FakeProvider(WalkHarness.Window(new FakeNode("A"))) { ThrowOnFacts = true };
        var root = Parse(h.Run(p));
        Assert.Equal("Unknown", root.GetProperty("class_name").GetString());
        Assert.Null(Opt(root, "framework"));
        Assert.Null(Opt(root, "framework_version"));
    }

    [Fact]
    public void AProbeThatReturnsTheWrongNumberOfResultsAnswersNull()
    {
        var h = new WalkHarness();
        h.Probe.Override = handles => new ProbeResult[handles.Count - 1];
        Assert.Null(h.Run(WalkHarness.Window(new FakeNode("A"))));
        h.Probe.Override = _ => null!;
        Assert.Null(h.Run(WalkHarness.Window(new FakeNode("A"))));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void AProbeThatAnswersForTooFewOrTooManyHandlesIsNotTrustedEvenIfEveryResultLooksFine(int delta)
    {
        var h = new WalkHarness();
        h.Probe.Override = handles => Enumerable.Range(0, handles.Count + delta)
            .Select(_ => new ProbeResult(true, true, true, 0, 0, 100, 100, 1f, false, false, false, null)).ToArray();
        Assert.Null(h.Run(WalkHarness.Window(new FakeNode("A"))));
    }

    [Fact]
    public void ASecureNodesNativeClassIsFilteredLikeAnyOther()
    {
        var h = new WalkHarness();
        var n = Kids(h.Run(WalkHarness.Window(new FakeNode("S") { Secure = true, NativeClassValue = "has space <x>" }))).Single();
        Assert.Equal("True", Opt(n, "secure"));
        Assert.Null(Opt(n, "native_class"));
    }

    [Fact]
    public void ANullChildIsNotEvenCountedAsAFault()
    {
        var assembler = new ManagedTreeAssembler(new FakeProbe(), new FakeSecure(), new FakeClock());
        var parent = new FakeNode("P") { ChildrenOverride = () => new IBugseeViewNode[] { null!, new FakeNode("Ok") } };
        Assert.NotNull(assembler.Build(new FakeProvider(WalkHarness.Window(parent))));
        Assert.Empty(assembler.FaultedMembers);
    }

    [Fact]
    public void TheFaultedMembersAreReportedForTheDeveloperByNameOnly()
    {
        var assembler = new ManagedTreeAssembler(new FakeProbe(), new FakeSecure(), new FakeClock());
        assembler.Build(new FakeProvider(WalkHarness.Window(new FakeNode("A").ThrowOn("Opacity", "StyleId"))));
        Assert.Equal(new[] { "Opacity" }, assembler.FaultedMembers.OrderBy(x => x).ToArray()); // the dropped node never reaches StyleId
        assembler.Build(new FakeProvider(WalkHarness.Window(new FakeNode("A") { Style = "x" }.ThrowOn("StyleId"))));
        Assert.Equal(new[] { "StyleId" }, assembler.FaultedMembers.ToArray()); // per walk, not accumulated
    }

    [Fact]
    public void AProbeThatThrowsEscapesTheAssemblerSoTheSourceAnswersNull()
    {
        var h = new WalkHarness();
        h.Probe.Throw = true;
        Assert.Throws<InvalidOperationException>(() => h.Run(WalkHarness.Window(new FakeNode("A"))));
    }
}
