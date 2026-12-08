using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BugseePlugin.Internal.Facade.Appearance;
using Xunit;

namespace BugseePlugin.Tests.Facade.Appearance;

/// <summary>
/// The name tables are not hand-typed (design rule 7): they are checked in both directions against fixtures extracted from the
/// pinned SDKs (Android 7.7.0 source, iOS 7.2.0 BugseeTheme.h) and against the public interfaces.
/// </summary>
public class AppearanceTableTests
{
    private static string Fixtures => Path.Combine(RepoPaths.NextRoot, "tests", "Bugsee.Tests", "Facade", "Appearance", "Fixtures");

    private static IReadOnlyList<(string Section, string Key, string Kind)> AndroidFixture()
    {
        var rows = new List<(string, string, string)>();
        var section = "";
        foreach (var raw in File.ReadAllLines(Path.Combine(Fixtures, "android-7.7.0-appearance-keys.txt")))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            if (line[0] == '[') { section = line.Trim('[', ']'); continue; }
            var parts = line.Split(' ');
            rows.Add((section, parts[0], parts[1]));
        }
        return rows;
    }

    private static IReadOnlyList<(string Property, string Kind, bool Applied)> IosFixture() =>
        File.ReadAllLines(Path.Combine(Fixtures, "ios-7.2.0-appearance-properties.txt"))
            .Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#')
            .Select(l => l.Split(' ')).Select(p => (p[0], p[1], p[2] == "applied")).ToList();

    [Fact]
    public void TheFixturesAreNotEmpty()
    {
        Assert.Equal(13 + 23, AndroidFixture().Count);
        Assert.Equal(27, IosFixture().Count);
    }

    [Theory]
    [InlineData("report", "Report")]
    [InlineData("feedback", "Feedback")]
    public void EveryAndroidKeyOfThePinnedSdkIsInTheTableExactlyOnceAndNoOtherKeyIs(string section, string areaName)
    {
        var area = Enum.Parse<AppearanceArea>(areaName);
        var expected = AndroidFixture().Where(r => r.Section == section).Select(r => r.Key).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var actual = AppearanceTable.Entries.Where(e => e.Area == area && e.AndroidKey != null).Select(e => e.AndroidKey!).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void EveryWritableIosPropertyOfThePinnedSdkIsInTheTableExactlyOnceAndNoOtherIsAndTheDeprecatedOnesAreNotApplied()
    {
        var expected = IosFixture().OrderBy(r => r.Property, StringComparer.Ordinal).ToArray();
        var actual = AppearanceTable.Entries.Where(e => e.IosKey != null).OrderBy(e => e.IosKey, StringComparer.Ordinal).ToArray();
        Assert.Equal(expected.Select(r => r.Property), actual.Select(e => e.IosKey));
        Assert.Equal(expected.Select(r => r.Applied), actual.Select(e => e.IosApplied));
    }

    [Fact]
    public void TheValueKindMatchesTheNativeKind()
    {
        foreach (var (_, key, kind) in AndroidFixture())
        {
            var e = AppearanceTable.Entries.Single(x => x.AndroidKey == key);
            Assert.Equal(kind == "string" ? AppearanceValueKind.Text : AppearanceValueKind.Color, e.Kind);
        }
        foreach (var (property, kind, _) in IosFixture())
        {
            var e = AppearanceTable.Entries.Single(x => x.IosKey == property);
            Assert.Equal(kind == "string" ? AppearanceValueKind.Text : AppearanceValueKind.Color, e.Kind);
        }
    }

    [Fact]
    public void ANameThatTheTwoPlatformsShareHasBothKeys()
    {
        var e = AppearanceTable.Find(AppearanceArea.Report, "TextColor")!;
        Assert.Equal("Report::TextColor", e.AndroidKey);
        Assert.Equal("reportTextColor", e.IosKey);
        Assert.Equal("Feedback::IncomingBubbleColor", AppearanceTable.Find(AppearanceArea.Feedback, "IncomingBubbleColor")!.AndroidKey);
        Assert.Equal("feedbackIncomingBubbleColor", AppearanceTable.Find(AppearanceArea.Feedback, "IncomingBubbleColor")!.IosKey);
    }

    [Fact]
    public void NamesAreUniquePerArea()
    {
        var dup = AppearanceTable.Entries.GroupBy(e => (e.Area, e.Name)).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.Empty(dup);
    }

    [Theory]
    [InlineData(typeof(IBugseeReportAppearance), "Report")]
    [InlineData(typeof(IBugseeFeedbackAppearance), "Feedback")]
    public void TheTableAndThePublicInterfaceListTheSameNamesWithTheSameKinds(Type iface, string areaName)
    {
        var area = Enum.Parse<AppearanceArea>(areaName);
        var props = iface.GetProperties().Where(p => p.GetCustomAttribute<ObsoleteAttribute>() == null).ToList();
        Assert.Equal(
            props.Select(p => p.Name).OrderBy(x => x, StringComparer.Ordinal),
            AppearanceTable.Entries.Where(e => e.Area == area).Select(e => e.Name).OrderBy(x => x, StringComparer.Ordinal));
        foreach (var p in props)
        {
            var e = AppearanceTable.Find(area, p.Name)!;
            var expected = e.Kind == AppearanceValueKind.Text ? typeof(string) : typeof(BugseeColor?);
            Assert.Equal(expected, p.PropertyType);
            Assert.True(p.CanRead && p.CanWrite);
        }
    }

    [Fact]
    public void KeyForIsNullForANameThePlatformLacksOrDoesNotApply()
    {
        var cell = AppearanceTable.Find(AppearanceArea.Report, "CellBackgroundColor")!;
        Assert.Null(cell.KeyFor(BugseePlugin.Internal.Safety.NativePlatform.Android));
        Assert.Equal("reportCellBackgroundColor", cell.KeyFor(BugseePlugin.Internal.Safety.NativePlatform.Ios));
        Assert.Null(AppearanceTable.Find(AppearanceArea.Report, "SendButtonColor")!.KeyFor(BugseePlugin.Internal.Safety.NativePlatform.Ios));
        Assert.Null(AppearanceTable.Find(AppearanceArea.Report, "TextColor")!.KeyFor(null));
    }
}
