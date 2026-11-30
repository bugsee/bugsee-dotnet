using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BugseePlugin.Internal.Facade.Performance;
using Xunit;

namespace BugseePlugin.Tests.Facade.Performance;

/// <summary>Design rule 7: the span status values are extracted from the pinned SDK files, not typed by hand.</summary>
public class SpanStatusTableTests
{
    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(RepoPaths.NextRoot, "tests", "Bugsee.Tests", "Facade", "Performance", "Fixtures", name));

    private static string[] IosMembers(string text) =>
        Regex.Matches(text, @"BGSSpanStatus(\w+)").Select(m => m.Groups[1].Value).ToArray();

    [Fact]
    public void EveryManagedStatusIsInTheTable()
    {
        Assert.Equal(Enum.GetValues<BugseeSpanStatus>(), SpanStatusTable.All);
    }

    [Fact]
    public void IosValuesAreTheOrdinalsOfTheShippedHeaderEnum()
    {
        var members = IosMembers(Fixture("ios-7.1.0-BGSSpanStatus.txt"));
        Assert.Equal(6, members.Length);
        foreach (var status in Enum.GetValues<BugseeSpanStatus>())
        {
            var index = Array.FindIndex(members, m => string.Equals(m, status.ToString(), StringComparison.OrdinalIgnoreCase));
            Assert.True(index >= 0, status + " has no iOS member");
            Assert.Equal(index, SpanStatusTable.IosValue(status));
            Assert.Equal((int)status, SpanStatusTable.IosValue(status));
        }
    }

    [Fact]
    public void AndroidNamesAreTheEnumConstantsOfTheShippedLibrary()
    {
        var constants = Fixture("android-7.6.1-SpanStatus.txt").Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Where(l => !l.StartsWith("//", StringComparison.Ordinal)).Select(l => l.Trim()).ToArray();
        Assert.Equal(6, constants.Length);
        var mapped = Enum.GetValues<BugseeSpanStatus>().Select(s => SpanStatusTable.AndroidName(s)).ToArray();
        Assert.Equal(constants.OrderBy(c => c, StringComparer.Ordinal), mapped.OrderBy(c => c, StringComparer.Ordinal));
        foreach (var status in Enum.GetValues<BugseeSpanStatus>())
        {
            var expected = constants.Single(c => string.Equals(c.Replace("_", ""), status.ToString(), StringComparison.OrdinalIgnoreCase));
            Assert.Equal(expected, SpanStatusTable.AndroidName(status));
        }
    }

    [Fact]
    public void AnUndefinedStatusHasNoValueOnEitherPlatform()
    {
        Assert.Null(SpanStatusTable.AndroidName((BugseeSpanStatus)99));
        Assert.Null(SpanStatusTable.IosValue((BugseeSpanStatus)(-1)));
    }

    [Fact]
    public void TheFixtureIsTheRealHeaderWhenItHasBeenFetched()
    {
        var dir = Path.Combine(RepoPaths.NextRoot, "src", "Bugsee.iOS.Bindings", "native", "Bugsee.xcframework");
        var header = Directory.Exists(dir)
            ? Directory.GetFiles(dir, "BGSSpan.h", SearchOption.AllDirectories).FirstOrDefault()
            : null;
        if (header == null)
        {
            return; // native not fetched on this machine: the fixture test above still pins the values
        }
        Assert.Equal(IosMembers(Fixture("ios-7.1.0-BGSSpanStatus.txt")), IosMembers(File.ReadAllText(header)).Take(6));
    }
}
