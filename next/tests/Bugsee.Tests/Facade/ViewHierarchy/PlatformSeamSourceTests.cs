using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace BugseePlugin.Tests.Facade.ViewHierarchy;

/// <summary>
/// The platform files cannot run on the host (they compile only for the android and ios targets), so these tests pin what they must be:
/// present, wired to the internal seams, thin (the logic is under Internal/**, unit tested), and free of posted work, timers and native
/// exception text. They do not prove the native calls work; that needs a device (docs/facade/p6-ui.md, "Unverified").
/// </summary>
public class PlatformSeamSourceTests
{
    private static string Read(string relative)
    {
        var path = Path.Combine(RepoPaths.NextRoot, relative.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(path), "missing platform file: " + relative);
        return File.ReadAllText(path);
    }

    private static string Strip(string source) => Regex.Replace(source, @"//[^\n]*|/\*.*?\*/", string.Empty, RegexOptions.Singleline);

    public static readonly object[][] Files =
    {
        new object[] { "src/Bugsee/Platforms/Android/Facade/Appearance/FacadeRuntime.Appearance.Android.cs", new[] { "CreateAppearanceNative", "INativeAppearance", "Appearance", "SetColor", "GetString" } },
        new object[] { "src/Bugsee/Platforms/Android/Facade/ViewHierarchy/FacadeRuntime.ViewHierarchy.Android.cs", new[] { "CreateViewHierarchyNative", "CaptureViewHierarchy", "SetViewHierarchySource", "GuardedProbeBatch", "RegistrySecureRegions", "OncePerRoot", "AndroidInputTypes", "Looper.MainLooper", "IsBlackout" } },
        new object[] { "src/Bugsee/Platforms/iOS/Facade/Appearance/FacadeRuntime.Appearance.iOS.cs", new[] { "CreateAppearanceNative", "BGSNetBridge", "SetAppearanceValue", "GetAppearanceValue", "ArgbConversion" } },
        new object[] { "src/Bugsee/Platforms/iOS/Facade/ViewHierarchy/FacadeRuntime.ViewHierarchy.iOS.cs", new[] { "CreateViewHierarchyNative", "CaptureViewHierarchy", "IosViewHierarchySlot.Set", "GuardedProbeBatch", "RegistrySecureRegions", "ConvertRectToCoordinateSpace", "NSThread.IsMain" } },
        new object[] { "src/Bugsee.Feedback/Platforms/Android/AndroidFeedbackNative.cs", new[] { "FeedbackAccess", "IFeedbackNative", "IFeedbackListener" } },
        new object[] { "src/Bugsee.Feedback/Platforms/iOS/IosFeedbackNative.cs", new[] { "BGSNetFeedbackBridge", "EnsureRegistered", "SetHandlers", "IFeedbackNative" } },
        new object[] { "src/Bugsee.Feedback/BugseeFeedback.cs", new[] { "Register", "FeedbackRegistrar", "MessageSent" } },
    };

    [Theory]
    [MemberData(nameof(Files))]
    public void ThePlatformFileExistsAndUsesTheSeamsItMust(string file, string[] required)
    {
        var code = Strip(Read(file));
        foreach (var token in required)
        {
            Assert.Contains(token, code);
        }
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void NoPostedWorkTimersSleepsOrNativeMessagesInPlatformCode(string file, string[] _)
    {
        var code = Strip(Read(file));
        foreach (var forbidden in new[] { "Task.Run", "ThreadPool", "Thread.Sleep", "NSTimer", "DispatchAfter", "InvokeOnMainThread", "BeginInvokeOnMainThread", "DispatchAsync", ".Post(", "new Handler", "RunOnUiThread", "Timer(", "ToString()" })
        {
            Assert.DoesNotContain(forbidden, code);
        }
        Assert.DoesNotMatch(@"\.Message\b", code); // an exception's or a native error's text
    }

    [Fact]
    public void TheAndroidFeedbackHelperIsReadAsTheStaticPropertyTheBindingGenerates()
    {
        // the generated binding exposes isAvailable()Z as a static property; calling it like a method is CS1955 on net8.0-android only
        var code = Strip(Read("src/Bugsee.Feedback/Platforms/Android/AndroidFeedbackNative.cs"));
        Assert.DoesNotContain("FeedbackAccess.IsAvailable(", code);
        Assert.Contains("FeedbackAccess.IsAvailable", code);
    }

    [Fact]
    public void EveryPlatformFacadeFileIsThin()
    {
        // thin = conversions only: no loops over user data and no more than a few hundred lines
        foreach (var dir in new[] { "src/Bugsee/Platforms/Android/Facade", "src/Bugsee/Platforms/iOS/Facade" })
        {
            var root = Path.Combine(RepoPaths.NextRoot, dir);
            Assert.True(Directory.Exists(root), dir);
            foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories).Where(f => f.Contains("Appearance") || f.Contains("ViewHierarchy")))
            {
                Assert.True(File.ReadAllLines(file).Length < 220, file + " is not thin");
            }
        }
    }

    [Fact]
    public void TheCoreGrantsTheFeedbackPackageItsInternals()
    {
        var code = Strip(Read("src/Bugsee/Internal/Facade/Feedback/FeedbackInternalsAccess.cs"));
        Assert.Contains("InternalsVisibleTo(\"Bugsee.Feedback\")", code);
    }
}
