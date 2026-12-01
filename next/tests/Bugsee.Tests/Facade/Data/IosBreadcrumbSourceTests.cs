using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace BugseePlugin.Tests.Facade.Data;

/// <summary>
/// Device finding (iOS simulator, smoke scenario): <c>Bugsee.AddBreadcrumb</c> returned false because <c>IosNativeData.AddBreadcrumb</c> threw
/// <c>InvalidCastException</c> at <c>((NSObject)crumb)</c>: the factory's crumb is a <c>BGSBreadcrumbWrapper</c> (a protocol proxy that is NOT an NSObject).
/// The platform file cannot run on the host, so this pins the shape that works: reach the native object through its handle.
/// </summary>
public class IosBreadcrumbSourceTests
{
    private static string Code()
    {
        var path = Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Platforms", "iOS", "Facade", "Data", "IosNativeData.cs");
        return Regex.Replace(File.ReadAllText(path), @"//[^\n]*|/\*.*?\*/", string.Empty, RegexOptions.Singleline);
    }

    [Fact]
    public void TheCrumbProxyIsNeverCastToNSObject() => Assert.DoesNotContain("(NSObject)crumb", Code());

    [Fact]
    public void TheMessageIsSetOnTheNativeObjectBehindTheCrumbHandle() => Assert.Contains("GetNSObject(crumb.Handle)", Code());
}
