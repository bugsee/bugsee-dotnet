using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace BugseePlugin.Maui.Tests;

/// <summary>
/// The host tests always replace the sink with a fake, so nothing else checks that the shipped iOS and Android builds call
/// <c>BugseeSecureViews.AddSecureView/RemoveSecureView</c>. This pins the platform branches of <c>PlatformSecureViewSink</c> by source.
/// </summary>
public class PlatformSinkSourceTests
{
    private static string Code()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "versions.json"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var path = Path.Combine(dir!.FullName, "src", "Bugsee.Maui", "Internal", "SecureViewSink.cs");
        return Regex.Replace(File.ReadAllText(path), @"//[^\n]*|/\*.*?\*/", string.Empty, RegexOptions.Singleline);
    }

    [Fact]
    public void CreateReturnsTheIosSinkOnIos() => Assert.Matches(@"#if IOS\s+return new IosSink\(\);", Code());

    [Fact]
    public void CreateReturnsTheAndroidSinkOnAndroid() => Assert.Matches(@"#elif ANDROID\s+return new AndroidSink\(\);", Code());

    [Fact]
    public void TheIosSinkCallsAddAndRemoveSecureView()
    {
        var code = Code();
        Assert.Contains("BugseeSecureViews.AddSecureView(v)", code);
        Assert.Contains("BugseeSecureViews.RemoveSecureView(v)", code);
        Assert.Contains("global::UIKit.UIView v", code);
        Assert.Contains("global::Android.Views.View v", code);
    }
}
