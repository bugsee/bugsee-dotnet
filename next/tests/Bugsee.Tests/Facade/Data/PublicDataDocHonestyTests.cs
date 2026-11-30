using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace BugseePlugin.Tests.Facade.Data;

/// <summary>Criterion 8: the public bool of Event/AddBreadcrumb/Notify makes no claim the SDK cannot verify.</summary>
public class PublicDataDocHonestyTests
{
    private static readonly string Source =
        File.ReadAllText(Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Public", "Bugsee.Data.cs"));

    private static string Returns(string method)
    {
        var m = Regex.Match(Source, @"<returns>(?<t>(?:(?!</returns>).)*)</returns>(?:(?!</returns>).)*?public static bool " + method + @"\(", RegexOptions.Singleline);
        Assert.True(m.Success, "returns doc not found for " + method);
        return m.Groups["t"].Value;
    }

    [Theory]
    [InlineData("Event")]
    [InlineData("AddBreadcrumb")]
    [InlineData("Notify")]
    public void Returns_doc_is_honest(string method)
    {
        var r = Returns(method);
        Assert.DoesNotContain("before launch", r);
        Assert.DoesNotContain("SDK accepted", r);
        Assert.Contains("handed to the SDK without error", r);
        Assert.Contains("no delivery answer", r);
        Assert.Contains("no native SDK", r);
    }
}
