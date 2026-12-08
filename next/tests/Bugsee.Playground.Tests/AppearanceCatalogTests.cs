using System.Reflection;
using System.Xml.Linq;
using Bugsee.Playground.Core;
using BugseePlugin;
using Xunit;

namespace Bugsee.Playground.Tests;

public class AppearanceCatalogTests
{
    /// <summary>Records every property set on a proxy of the appearance interfaces; reads return what was set.</summary>
    public class Recorder : DispatchProxy
    {
        public Dictionary<string, object?> Values { get; set; } = new();
        public string Area { get; set; } = "";
        public Recorder? Report { get; set; }
        public Recorder? Feedback { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            var name = targetMethod!.Name;
            if (name == "get_Report") { return Report; }
            if (name == "get_Feedback") { return Feedback; }
            if (name.StartsWith("set_")) { Values[name[4..]] = args![0]; return null; }
            if (name.StartsWith("get_")) { return Values.TryGetValue(name[4..], out var v) ? v : null; }
            throw new NotSupportedException(name);
        }
    }

    private static (IBugseeAppearance Appearance, Recorder Report, Recorder Feedback) Fake()
    {
        var report = DispatchProxy.Create<IBugseeReportAppearance, Recorder>();
        var feedback = DispatchProxy.Create<IBugseeFeedbackAppearance, Recorder>();
        var root = DispatchProxy.Create<IBugseeAppearance, Recorder>();
        var r = (Recorder)(object)report;
        var f = (Recorder)(object)feedback;
        var rootRec = (Recorder)(object)root;
        rootRec.Report = r;
        rootRec.Feedback = f;
        return (root, r, f);
    }

    private static PropertyInfo[] ApiProperties(Type t) => t.GetProperties().Where(p => p.PropertyType == typeof(BugseeColor?) || p.PropertyType == typeof(string)).ToArray();

    [Fact]
    public void The_catalog_lists_exactly_the_properties_of_both_interfaces()
    {
        foreach (var (area, type) in new[] { (AppearanceArea.Report, typeof(IBugseeReportAppearance)), (AppearanceArea.Feedback, typeof(IBugseeFeedbackAppearance)) })
        {
            var expected = type.GetProperties().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
            var actual = AppearanceCatalog.For(area).Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
            Assert.Equal(expected, actual);
        }
        Assert.Equal(AppearanceCatalog.For(AppearanceArea.Report).Count + AppearanceCatalog.For(AppearanceArea.Feedback).Count, AppearanceCatalog.Properties.Count);
    }

    [Fact]
    public void Text_properties_are_the_string_ones_and_the_rest_are_colours()
    {
        foreach (var p in AppearanceCatalog.Properties)
        {
            var type = p.Area == AppearanceArea.Report ? typeof(IBugseeReportAppearance) : typeof(IBugseeFeedbackAppearance);
            var isText = type.GetProperty(p.Name)!.PropertyType == typeof(string);
            Assert.Equal(isText ? AppearanceKind.Text : AppearanceKind.Color, p.Kind);
        }
        Assert.Equal(4, AppearanceCatalog.For(AppearanceArea.Report).Count(p => p.Kind == AppearanceKind.Text));
    }

    [Fact]
    public void Platform_flags_match_the_remarks_in_the_public_xml_docs()
    {
        var xml = Path.Combine(AppContext.BaseDirectory, "Bugsee.xml");
        Assert.True(File.Exists(xml), "Bugsee.xml must be next to the test assembly");
        var doc = XDocument.Load(xml);
        foreach (var p in AppearanceCatalog.Properties)
        {
            var key = $"P:BugseePlugin.IBugsee{p.Area}Appearance.{p.Name}";
            var member = doc.Descendants("member").Single(m => (string?)m.Attribute("name") == key);
            var remarks = member.Element("remarks")!.Value;
            Assert.Equal(!remarks.Contains("not available on Android"), p.OnAndroid);
            Assert.Equal(!remarks.Contains("not available on iOS"), p.OnIos);
            Assert.True(p.OnAndroid || p.OnIos);
        }
    }

    [Fact]
    public void Reset_sets_every_property_to_null()
    {
        var (a, r, f) = Fake();
        r.Values["BackgroundColor"] = BugseeColor.FromArgb(1);
        AppearanceCatalog.Apply(a, AppearancePreset.Reset);
        Assert.Equal(AppearanceCatalog.For(AppearanceArea.Report).Select(p => p.Name).Order(), r.Values.Keys.Order());
        Assert.Equal(AppearanceCatalog.For(AppearanceArea.Feedback).Select(p => p.Name).Order(), f.Values.Keys.Order());
        Assert.All(r.Values.Values.Concat(f.Values.Values), v => Assert.Null(v));
    }

    [Theory]
    [InlineData(AppearancePreset.Dark)]
    [InlineData(AppearancePreset.Pink)]
    public void A_theme_sets_the_main_colours_of_both_areas_and_nothing_unknown(AppearancePreset preset)
    {
        var (a, r, f) = Fake();
        AppearanceCatalog.Apply(a, preset);
        Assert.IsType<BugseeColor>(f.Values["BackgroundColor"]);
        Assert.IsType<BugseeColor>(r.Values["BackgroundColor"]);
        Assert.IsType<BugseeColor>(f.Values["IncomingBubbleColor"]);
        Assert.IsType<BugseeColor>(r.Values["TextColor"]);
        var known = AppearanceCatalog.Properties.Select(p => p.Area + "." + p.Name).ToHashSet();
        Assert.All(r.Values.Keys, k => Assert.Contains("Report." + k, known));
        Assert.All(f.Values.Keys, k => Assert.Contains("Feedback." + k, known));
    }

    [Fact]
    public void Dark_and_Pink_differ_and_Dark_has_a_dark_background()
    {
        var (a1, r1, f1) = Fake();
        var (a2, r2, f2) = Fake();
        AppearanceCatalog.Apply(a1, AppearancePreset.Dark);
        AppearanceCatalog.Apply(a2, AppearancePreset.Pink);
        Assert.NotEqual(f1.Values["BackgroundColor"], f2.Values["BackgroundColor"]);
        var bg = (BugseeColor)f1.Values["BackgroundColor"]!;
        Assert.True(bg.R < 0x40 && bg.G < 0x40 && bg.B < 0x40 && bg.A == 255);
    }

    [Fact]
    public void A_report_preset_also_sets_the_placeholders()
    {
        var (a, r, _) = Fake();
        AppearanceCatalog.Apply(a, AppearancePreset.Pink);
        Assert.Equal("What went wrong?", r.Values["SummaryPlaceholder"]);
    }

    [Fact]
    public void SetColor_and_SetText_write_the_named_property_of_the_right_area()
    {
        var (a, r, f) = Fake();
        var color = BugseeColor.FromArgb(255, 1, 2, 3);
        AppearanceCatalog.SetColor(a, AppearanceCatalog.For(AppearanceArea.Feedback).Single(p => p.Name == "BarsColor"), color);
        AppearanceCatalog.SetText(a, AppearanceCatalog.For(AppearanceArea.Report).Single(p => p.Name == "EmailPlaceholder"), "mail");
        Assert.Equal(color, f.Values["BarsColor"]);
        Assert.Equal("mail", r.Values["EmailPlaceholder"]);
        AppearanceCatalog.SetColor(a, AppearanceCatalog.For(AppearanceArea.Feedback).Single(p => p.Name == "BarsColor"), null);
        Assert.Null(f.Values["BarsColor"]);
    }

    [Fact]
    public void SetColor_on_a_text_property_and_SetText_on_a_colour_property_throw()
    {
        var (a, _, _) = Fake();
        Assert.Throws<ArgumentException>(() => AppearanceCatalog.SetColor(a, AppearanceCatalog.For(AppearanceArea.Report).Single(p => p.Name == "SummaryPlaceholder"), BugseeColor.Empty));
        Assert.Throws<ArgumentException>(() => AppearanceCatalog.SetText(a, AppearanceCatalog.For(AppearanceArea.Report).Single(p => p.Name == "TextColor"), "x"));
    }

    [Theory]
    [InlineData("#336699", 255, 0x33, 0x66, 0x99)]
    [InlineData("336699", 255, 0x33, 0x66, 0x99)]
    [InlineData("#80336699", 0x80, 0x33, 0x66, 0x99)]
    [InlineData("  #ff0000  ", 255, 255, 0, 0)]
    [InlineData("#abcdef", 255, 0xAB, 0xCD, 0xEF)]
    public void Colours_parse(string text, int a, int r, int g, int b)
    {
        Assert.True(AppearanceCatalog.TryParseColor(text, out var c));
        Assert.Equal(BugseeColor.FromArgb((byte)a, (byte)r, (byte)g, (byte)b), c);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("#12345")]
    [InlineData("#1234567")]
    [InlineData("#GG0000")]
    [InlineData("red")]
    public void Bad_colours_do_not_parse(string? text) => Assert.False(AppearanceCatalog.TryParseColor(text, out _));
}
