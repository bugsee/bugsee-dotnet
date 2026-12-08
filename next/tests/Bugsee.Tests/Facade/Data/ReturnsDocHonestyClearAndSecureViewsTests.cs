using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace BugseePlugin.Tests.Facade.Data;

/// <summary>The returns docs of ClearAttribute, ClearAllAttributes and the secure-view forwarders must not claim SDK acceptance (the native calls return void).</summary>
public class ReturnsDocHonestyClearAndSecureViewsTests
{
    private static string Read(params string[] parts)
    {
        var all = new string[parts.Length + 1];
        all[0] = RepoPaths.NextRoot;
        parts.CopyTo(all, 1);
        return File.ReadAllText(Path.Combine(all));
    }

    private static void AssertHonest(string returns)
    {
        Assert.DoesNotContain("SDK accepted", returns);
        Assert.Contains("handed to the SDK without error", returns);
        Assert.Contains("no answer", returns);
    }

    [Theory]
    [InlineData("ClearAttribute")]
    [InlineData("ClearAllAttributes")]
    public void Clear_returns_doc_is_honest(string method)
    {
        var src = Read("src", "Bugsee", "Public", "Bugsee.Data.cs");
        var m = Regex.Match(src, @"<returns>(?<t>(?:(?!</returns>).)*)</returns>(?:(?!</returns>).)*?public static bool " + method + @"\(", RegexOptions.Singleline);
        Assert.True(m.Success);
        AssertHonest(m.Groups["t"].Value);
    }

    [Theory]
    [InlineData("Android", "BugseeSecureViews.Android.cs", 4)]
    [InlineData("iOS", "BugseeSecureViews.iOS.cs", 3)]
    public void Secure_view_returns_docs_are_honest(string platform, string file, int expected)
    {
        var src = Read("src", "Bugsee", "Platforms", platform, "Facade", "Privacy", file);
        var ms = Regex.Matches(src, @"<returns>(?<t>(?:(?!</returns>).)*)</returns>", RegexOptions.Singleline);
        Assert.Equal(expected, ms.Count);
        foreach (Match m in ms) AssertHonest(m.Groups["t"].Value);
    }
}
