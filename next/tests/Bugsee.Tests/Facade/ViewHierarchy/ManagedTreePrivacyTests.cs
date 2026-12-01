using System.Linq;
using System.Text.Json;
using BugseePlugin.Internal.Facade.ViewHierarchy;
using Xunit;
using static BugseePlugin.Tests.Facade.ViewHierarchy.WalkHarness;

namespace BugseePlugin.Tests.Facade.ViewHierarchy;

/// <summary>
/// Design 6.2: privacy by construction, each check failing closed in its own direction. Nothing a user sees as text can
/// be read through the node interface; what remains are identifiers, and those are filtered, capped and withheld.
/// </summary>
public class ManagedTreePrivacyTests
{
    private static JsonElement Page(WalkHarness h, params FakeNode[] kids) =>
        Subitems(Subitems(Parse(h.Run(WalkHarness.Window(kids)))).Single()).First();

    private static JsonElement[] Kids(WalkHarness h, params FakeNode[] kids) =>
        Subitems(Subitems(Parse(h.Run(WalkHarness.Window(kids)))).Single()).ToArray();

    // ---- secure boundary ----

    [Fact]
    public void AManagedSecureBoundaryIsOneNodeWithNothingBelowAndNoIdentifiers()
    {
        var h = new WalkHarness();
        var inner = new FakeNode("Inner") { Automation = "innerId" };
        var secure = new FakeNode("MyApp.PasswordEntry")
        {
            Secure = true, Automation = "pwd", Style = "pwdName", OpacityValue = 0.5, Enabled = false, Z = 2,
            NativeClassValue = "android.widget.EditText",
        }.At(42, 560, 996, 132).Add(inner);
        var n = Kids(h, secure).Single();
        Assert.Equal("MyApp.PasswordEntry", n.GetProperty("class_name").GetString());
        Assert.Equal("[42,560,996,132]", n.GetProperty("bounds").GetRawText());
        Assert.Equal("True", Opt(n, "secure"));
        Assert.Equal("android.widget.EditText", Opt(n, "native_class"));
        Assert.Null(Opt(n, "automation_id"));
        Assert.Null(Opt(n, "name"));
        Assert.Null(Opt(n, "alpha"));
        Assert.Null(Opt(n, "enabled"));
        Assert.Null(Opt(n, "z_index"));
        Assert.False(n.TryGetProperty("subitems", out _));
        Assert.Equal(0, secure.Reads("Children"));
        Assert.Equal(0, secure.Reads("AutomationId"));
        Assert.Equal(0, secure.Reads("StyleId"));
        Assert.Equal(0, inner.Reads("AutomationId"));
    }

    [Fact]
    public void ANativeSecureViewIsReportedTheSameWayAndWhatWasCollectedBelowIsNotEmitted()
    {
        var h = new WalkHarness();
        var inner = new FakeNode("Inner") { Automation = "innerId" };
        var field = new FakeNode("MyApp.Entry") { NativeSecure = true, Automation = "pwd" }.Add(inner);
        var n = Kids(h, field).Single();
        Assert.Equal("True", Opt(n, "secure"));
        Assert.False(n.TryGetProperty("subitems", out _));
        Assert.Null(Opt(n, "automation_id"));
        Assert.Equal(0, field.Reads("AutomationId"));
        Assert.Equal(0, inner.Reads("AutomationId"));
    }

    [Fact]
    public void ANativeSecureViewOutsideTheClipDoesNotLetWhatIsBelowItEmerge()
    {
        var h = new WalkHarness();
        var below = new FakeNode("InsideTheWindow").At(0, 0, 10, 10);
        var field = new FakeNode("Field") { NativeSecure = true }.At(9000, 9000, 10, 10).Add(below);
        var kids = Kids(h, field, new FakeNode("Other"));
        Assert.Equal(new[] { "Other" }, kids.Select(k => k.GetProperty("class_name").GetString()).ToArray());
    }

    [Fact]
    public void ASecureCheckThatThrowsMeansSecure()
    {
        var h = new WalkHarness();
        var field = new FakeNode("MyApp.Maybe") { Automation = "id" }.ThrowOn("IsSecureBoundary").Add(new FakeNode("Inner"));
        var n = Kids(h, field).Single();
        Assert.Equal("True", Opt(n, "secure"));
        Assert.False(n.TryGetProperty("subitems", out _));
        Assert.Equal(0, field.Reads("Children"));
    }

    [Fact]
    public void ASecureNodeDoesNotAffectItsSiblings()
    {
        var h = new WalkHarness();
        var kids = Kids(h, new FakeNode("A") { Automation = "a" }, new FakeNode("S") { Secure = true }, new FakeNode("B") { Automation = "b" });
        Assert.Equal(new[] { "a", null, "b" }, kids.Select(k => Opt(k, "automation_id")).ToArray());
    }

    // ---- registered secure rectangles ----

    [Fact]
    public void ANodeThatIntersectsARegisteredSecureRectangleLosesItsIdentifiersButKeepsItsGeometry()
    {
        var h = new WalkHarness();
        h.Secure.Rects.Add(new ScreenRect(40, 400, 200, 500));
        var over = new FakeNode("Over") { Automation = "id", Style = "name", Enabled = false }.At(0, 450, 300, 100);
        var away = new FakeNode("Away") { Automation = "id2", Style = "name2" }.At(0, 1000, 300, 100);
        var kids = Kids(h, over, away);
        Assert.Null(Opt(kids[0], "automation_id"));
        Assert.Null(Opt(kids[0], "name"));
        Assert.Equal("False", Opt(kids[0], "enabled"));
        Assert.Equal("[0,450,300,100]", kids[0].GetProperty("bounds").GetRawText());
        Assert.Equal("id2", Opt(kids[1], "automation_id"));
        Assert.Equal("name2", Opt(kids[1], "name"));
        Assert.Equal(0, over.Reads("AutomationId"));
    }

    [Fact]
    public void TouchingASecureRectangleOnlyAtItsEdgeDoesNotCount()
    {
        var h = new WalkHarness();
        h.Secure.Rects.Add(new ScreenRect(100, 0, 200, 100));
        var kids = Kids(h, new FakeNode("Touching") { Automation = "id" }.At(0, 0, 100, 100));
        Assert.Equal("id", Opt(kids.Single(), "automation_id"));
    }

    [Fact]
    public void AFailingSecureRegionReadMeansEveryNodeIntersects()
    {
        var h = new WalkHarness();
        h.Secure.Throw = true;
        var kids = Kids(h, new FakeNode("A") { Automation = "a", Style = "b" });
        Assert.Null(Opt(kids.Single(), "automation_id"));
        Assert.Null(Opt(kids.Single(), "name"));
    }

    [Fact]
    public void ANodeWithUnknownGeometryLosesIdentifiersOnlyWhenARectangleIsRegistered()
    {
        var none = new WalkHarness();
        Assert.Equal("id", Opt(Kids(none, new FakeNode("U") { Automation = "id" }.At(double.NaN, 0, 1, 1)).Single(), "automation_id"));
        var some = new WalkHarness();
        some.Secure.Rects.Add(new ScreenRect(0, 0, 1, 1));
        Assert.Null(Opt(Kids(some, new FakeNode("U") { Automation = "id" }.At(double.NaN, 0, 1, 1)).Single(), "automation_id"));
    }

    [Fact]
    public void TheSecureRegionsAreReadOncePerWalk()
    {
        var h = new WalkHarness();
        h.Secure.Rects.Add(new ScreenRect(0, 0, 1, 1));
        Parse(h.Run(WalkHarness.Window(new FakeNode("A"), new FakeNode("B"), new FakeNode("C"))));
        Assert.Equal(1, h.Secure.Calls);
    }

    // ---- identifiers ----

    [Fact]
    public void IdentifiersOfNodesThatAreNotEmittedAreNeverRead()
    {
        var h = new WalkHarness();
        var detached = new FakeNode("D") { Attached = false, Automation = "x", Style = "y" };
        var offScreen = new FakeNode("O", BugseeViewNodeKind.Page) { Automation = "x", Style = "y" }.At(9999, 0, 10, 10);
        var failed = new FakeNode("F") { ProbeOk = false, Automation = "x", Style = "y" };
        Parse(h.Run(WalkHarness.Window(detached, offScreen, failed, new FakeNode("K"))));
        foreach (var n in new[] { detached, offScreen, failed })
        {
            Assert.Equal(0, n.Reads("AutomationId"));
            Assert.Equal(0, n.Reads("StyleId"));
        }
    }

    [Theory]
    [InlineData(99, true)]
    [InlineData(100, false)]
    public void AutomationIdsLongerThanNinetyNineCharactersAreOmitted(int length, bool kept)
    {
        var h = new WalkHarness();
        var n = Kids(h, new FakeNode("A") { Automation = new string('x', length) }).Single();
        Assert.Equal(kept, Opt(n, "automation_id") != null);
    }

    [Theory]
    [InlineData("a\u0000b\nc\td", "abcd")]
    [InlineData("\u0001\u0002", null)]
    [InlineData("", null)]
    [InlineData("Login-Button.1", "Login-Button.1")]
    [InlineData("café \U0001F600", "café \U0001F600")]
    public void AutomationIdsHaveControlCharactersStrippedAndInvalidTextOmitted(string id, string? expected)
    {
        var h = new WalkHarness();
        var n = Kids(h, new FakeNode("A") { Automation = id }).Single();
        Assert.Equal(expected, Opt(n, "automation_id"));
        Parse(h.Run(WalkHarness.Window(new FakeNode("A") { Automation = id }))); // always valid JSON
    }

    [Fact]
    public void AnAutomationIdWithALoneSurrogateIsOmittedAndTheJsonStaysValid()
    {
        // not an InlineData row: attribute metadata cannot carry a lone surrogate
        var h = new WalkHarness();
        var json = h.Run(WalkHarness.Window(new FakeNode("A") { Automation = "bad" + '\ud800' + "end", Style = "ok" }));
        var n = Subitems(Subitems(Parse(json)).Single()).Single();
        Assert.Null(Opt(n, "automation_id"));
        Assert.Equal("ok", Opt(n, "name"));
    }

    [Theory]
    [InlineData("loginButton", true)]
    [InlineData("_private1", true)]
    [InlineData("1abc", false)]
    [InlineData("has space", false)]
    [InlineData("a-b", false)]
    [InlineData("Hello, Ann", false)]
    [InlineData("café", false)]
    [InlineData("", false)]
    public void StyleIdIsEmittedOnlyWhenItIsACodeIdentifier(string name, bool kept)
    {
        var h = new WalkHarness();
        var n = Kids(h, new FakeNode("A") { Style = name }).Single();
        Assert.Equal(kept ? name : null, Opt(n, "name"));
    }

    [Theory]
    [InlineData(64, true)]
    [InlineData(65, false)]
    public void StyleIdLongerThanSixtyFourCharactersIsOmitted(int length, bool kept)
    {
        var h = new WalkHarness();
        var n = Kids(h, new FakeNode("A") { Style = new string('n', length) }).Single();
        Assert.Equal(kept, Opt(n, "name") != null);
    }

    // ---- secure windows ----

    [Fact]
    public void AWindowWhoseNativeWindowIsSecureIsOmittedWhole()
    {
        var h = new WalkHarness();
        var secureWindow = new FakeNode("W1", BugseeViewNodeKind.Window) { WindowSecure = true }.At(0, 0, 100, 100).Add(new FakeNode("InW1"));
        var normal = new FakeNode("W2", BugseeViewNodeKind.Window).At(0, 0, 100, 100).Add(new FakeNode("InW2"));
        var root = Parse(h.Run(secureWindow, normal));
        Assert.Equal(new[] { "W2", "InW2" }, All(root).Skip(1).Select(n => n.GetProperty("class_name").GetString()).ToArray());
    }

    [Fact]
    public void WhenEveryWindowIsSecureThereIsNothingToReport()
    {
        var h = new WalkHarness();
        Assert.Null(h.Run(new FakeNode("W1", BugseeViewNodeKind.Window) { WindowSecure = true }));
    }
}
