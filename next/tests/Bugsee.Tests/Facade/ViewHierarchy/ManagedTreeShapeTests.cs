using System.Globalization;
using System.Linq;
using System.Text.Json;
using BugseePlugin.Internal.Facade.ViewHierarchy;
using Xunit;
using static BugseePlugin.Tests.Facade.ViewHierarchy.WalkHarness;

namespace BugseePlugin.Tests.Facade.ViewHierarchy;

/// <summary>Design maui-vh-design 5.3 and 5.4: the payload the viewer reads (schema golden tests).</summary>
public class ManagedTreeShapeTests
{
    private static JsonElement Walk(WalkHarness h, params FakeNode[] roots) => Parse(h.Run(roots));

    [Fact]
    public void TheRootIsOneObjectWithTheFrameworkFacts()
    {
        var h = new WalkHarness();
        var root = Walk(h, Window(new FakeNode("MyApp.Page", BugseeViewNodeKind.Page).At(0, 63, 1080, 2337)));
        Assert.Equal(JsonValueKind.Object, root.ValueKind);
        Assert.Equal("0", root.GetProperty("id").GetString());
        Assert.Equal("Microsoft.Maui.Controls.Application", root.GetProperty("class_name").GetString());
        Assert.Equal("root", Opt(root, "kind"));
        Assert.Equal("maui", Opt(root, "framework"));
        Assert.Equal("9.0.120", Opt(root, "framework_version"));
        Assert.NotNull(Opt(root, "walk_ms"));
    }

    [Fact]
    public void RootBoundsAreTheUnionOfTheWindows()
    {
        var h = new WalkHarness();
        var root = Walk(h, Window(new FakeNode().At(0, 0, 10, 10)));
        Assert.Equal("[0,0,1080,2400]", root.GetProperty("bounds").GetRawText());
    }

    [Fact]
    public void NodesCarryTheViewerKeysAndPreOrderIds()
    {
        var h = new WalkHarness();
        var entry = new FakeNode("MyApp.Entry").At(42, 400, 996, 132);
        var button = new FakeNode("MyApp.Button").At(42, 740, 996, 147);
        var page = new FakeNode("MyApp.LoginPage", BugseeViewNodeKind.Page).At(0, 63, 1080, 2337).Add(entry, button);
        var root = Walk(h, Window(page));

        var ids = All(root).Select(n => n.GetProperty("id").GetString()).ToArray();
        Assert.Equal(new[] { "0", "1", "2", "3", "4" }, ids);
        var names = All(root).Select(n => n.GetProperty("class_name").GetString()).ToArray();
        Assert.Equal(new[] { "Microsoft.Maui.Controls.Application", "MyApp.MainWindow", "MyApp.LoginPage", "MyApp.Entry", "MyApp.Button" }, names);
        Assert.Equal("[42,400,996,132]", All(root).Single(n => n.GetProperty("id").GetString() == "3").GetProperty("bounds").GetRawText());
        Assert.Equal("window", Opt(All(root).ElementAt(1), "kind"));
    }

    [Fact]
    public void AndroidBoundsAreWholeNumbersAndIosBoundsHaveTwoDecimals()
    {
        var node = new FakeNode().At(10.4, 20.6, 100.5, 7.49);
        var android = new WalkHarness();
        Assert.Equal("[10,21,101,7]", All(Walk(android, Window(node))).Single(n => n.GetProperty("class_name").GetString() == "MyApp.Thing").GetProperty("bounds").GetRawText());

        var ios = new WalkHarness();
        ios.Probe.Rounding = BoundsRounding.TwoDecimals;
        node.At(10.12345, 20.6, 100.5, 7.499);
        Assert.Equal("[10.12,20.6,100.5,7.5]", All(Walk(ios, Window(node))).Single(n => n.GetProperty("class_name").GetString() == "MyApp.Thing").GetProperty("bounds").GetRawText());
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("ar-SA")]
    [InlineData("fr-FR")]
    public void NumbersUseADotWhateverTheCulture(string culture)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            var h = new WalkHarness();
            h.Probe.Rounding = BoundsRounding.TwoDecimals;
            h.Clock.StepMs = 0.25;
            var node = new FakeNode { OpacityValue = 0.5 }.At(1.5, 2.25, 3.75, 4.5);
            var json = h.Run(Window(node))!;
            Assert.Contains("[1.5,2.25,3.75,4.5]", json);
            Assert.Contains("\"alpha\":0.5", json);
            Assert.DoesNotContain("1,5", json);
            Assert.Matches("\"walk_ms\":[0-9]+(\\.[0-9])?[,}]", json);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void ChildrenComeBackToFrontByZIndexAndStayStableForEqualValues()
    {
        var h = new WalkHarness();
        var a = new FakeNode("A") { Z = 2 };
        var b = new FakeNode("B") { Z = 0 };
        var c = new FakeNode("C") { Z = 2 };
        var d = new FakeNode("D") { Z = -1 };
        var e = new FakeNode("E") { Z = 0 };
        var root = Walk(h, Window(a, b, c, d, e));
        var order = Subitems(Subitems(root).Single()).Select(n => n.GetProperty("class_name").GetString());
        Assert.Equal(new[] { "D", "B", "E", "A", "C" }, order);
    }

    [Fact]
    public void ANonFiniteRectHasNoBoundsKeyButTheNodeIsStillListed()
    {
        var h = new WalkHarness();
        var bad = new FakeNode("Nan").At(double.NaN, 0, 10, 10);
        var inf = new FakeNode("Inf").At(0, 0, double.PositiveInfinity, 10);
        var root = Walk(h, Window(bad, inf));
        var nodes = Subitems(Subitems(root).Single()).ToList();
        Assert.Equal(2, nodes.Count);
        Assert.All(nodes, n => Assert.False(n.TryGetProperty("bounds", out _)));
    }

    [Fact]
    public void ACompositeHasNoViewOfItsOwnAndTakesTheUnionOfItsChildren()
    {
        var h = new WalkHarness();
        var shell = new FakeNode("Microsoft.Maui.Controls.ShellItem", BugseeViewNodeKind.Composite) { Handle = null }
            .Add(new FakeNode("P1").At(10, 20, 30, 40), new FakeNode("P2").At(100, 5, 10, 10));
        var root = Walk(h, Window(shell));
        var composite = Subitems(Subitems(root).Single()).Single();
        Assert.Equal("composite", Opt(composite, "kind"));
        Assert.Equal("[10,5,100,55]", composite.GetProperty("bounds").GetRawText());
        Assert.Equal(2, Subitems(composite).Count());
    }

    [Fact]
    public void ACompositeWithNothingToShowIsNotEmitted()
    {
        var h = new WalkHarness();
        var shell = new FakeNode("S", BugseeViewNodeKind.Composite) { Handle = null }.Add(new FakeNode("Hidden") { Visible = false });
        var root = Walk(h, Window(shell, new FakeNode("Kept")));
        var kids = Subitems(Subitems(root).Single()).Select(n => n.GetProperty("class_name").GetString()).ToArray();
        Assert.Equal(new[] { "Kept" }, kids);
    }

    [Fact]
    public void OptionsDescribeTheNodeWithTheViewerVocabulary()
    {
        var h = new WalkHarness();
        var node = new FakeNode("MyApp.Photo")
        {
            OpacityValue = 0.5,
            Enabled = false,
            InputTransparentValue = true,
            Z = 3,
            ContentValue = BugseeViewContentKind.Image,
            NativeClassValue = "com.microsoft.maui.platform.ImageView",
            Automation = "Avatar",
            Style = "avatarImage",
        };
        var n = Subitems(Subitems(Walk(h, Window(node))).Single()).Single();
        Assert.Equal("0.5", Opt(n, "alpha"));
        Assert.Equal("False", Opt(n, "enabled"));
        Assert.Equal("True", Opt(n, "input_transparent"));
        Assert.Equal("3", Opt(n, "z_index"));
        Assert.Equal("image", Opt(n, "content_kind"));
        Assert.Equal("com.microsoft.maui.platform.ImageView", Opt(n, "native_class"));
        Assert.Equal("Avatar", Opt(n, "automation_id"));
        Assert.Equal("avatarImage", Opt(n, "name"));
    }

    [Fact]
    public void AnOrdinaryNodeCarriesNoDefaultOptions()
    {
        var h = new WalkHarness();
        var n = Subitems(Subitems(Walk(h, Window(new FakeNode("MyApp.Plain")))).Single()).Single();
        Assert.False(n.TryGetProperty("options", out _));
    }

    [Theory]
    [InlineData(BugseeViewContentKind.Web, "web")]
    [InlineData(BugseeViewContentKind.Map, "map")]
    [InlineData(BugseeViewContentKind.Media, "media")]
    [InlineData(BugseeViewContentKind.Drawing, "drawing")]
    [InlineData(BugseeViewContentKind.NativeHost, "native_host")]
    public void ContentThatIsNotMadeOfViewsIsALeafAndItsInsideIsNeverRead(BugseeViewContentKind kind, string expected)
    {
        var h = new WalkHarness();
        var inner = new FakeNode("Inner");
        var host = new FakeNode("MyApp.Host") { ContentValue = kind }.Add(inner);
        var n = Subitems(Subitems(Walk(h, Window(host))).Single()).Single();
        Assert.Equal(expected, Opt(n, "content_kind"));
        Assert.False(n.TryGetProperty("subitems", out _));
        Assert.Equal(0, host.Reads("Children"));
    }

    [Fact]
    public void ABaseClassNameIsGivenOnlyWhenItDiffersAndAnInvalidClassNameFallsBackToIt()
    {
        var h = new WalkHarness();
        var same = new FakeNode("A.B") { BaseType = "A.B" };
        var diff = new FakeNode("MyApp.Login") { BaseType = "Microsoft.Maui.Controls.ContentPage" };
        var bad = new FakeNode("Weird <secret text>!") { BaseType = "Microsoft.Maui.Controls.Button" };
        var tooLong = new FakeNode(new string('a', 121)) { BaseType = "Microsoft.Maui.Controls.Label" };
        var kids = Subitems(Subitems(Walk(h, Window(same, diff, bad, tooLong))).Single()).ToList();
        Assert.False(kids[0].TryGetProperty("base_class_name", out _));
        Assert.Equal("Microsoft.Maui.Controls.ContentPage", kids[1].GetProperty("base_class_name").GetString());
        Assert.Equal("Microsoft.Maui.Controls.Button", kids[2].GetProperty("class_name").GetString());
        Assert.False(kids[2].TryGetProperty("base_class_name", out _));
        Assert.Equal("Microsoft.Maui.Controls.Label", kids[3].GetProperty("class_name").GetString());
    }

    [Fact]
    public void NothingToReportAnswersNull()
    {
        var h = new WalkHarness();
        Assert.Null(h.Run(new FakeProvider()));
        Assert.Null(h.Run(new FakeNode("W", BugseeViewNodeKind.Window) { Visible = false }));
    }

    [Fact]
    public void ThePayloadIsCompactValidJson()
    {
        var h = new WalkHarness();
        var json = h.Run(Window(new FakeNode("A"), new FakeNode("B")))!;
        Assert.DoesNotContain("\n", json);
        Assert.DoesNotContain(": ", json);
        using var doc = JsonDocument.Parse(json);
        Assert.Equal(JsonValueKind.Object, doc.RootElement.ValueKind);
    }
}
