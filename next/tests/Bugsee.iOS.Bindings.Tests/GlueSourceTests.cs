using System;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace BugseePlugin.Bindings.iOS.Tests;

/// <summary>Structural assertions on the hand-written Objective-C glue (workbook 1.6, 2.3, 2.4, 2.5, 4, 5, 8).
/// They read the source, because the workflow that produced it had no device.</summary>
public class GlueSourceTests
{
    private static string Bridge() => ObjcSource.ReadGlue("src/BGSNetBridge.m");

    private static string Method(string signature) => ObjcSource.Body(Bridge(), signature);

    // ---- one type string (2.4.3)

    [Fact]
    public void TheWrapperTypeStringIsDefinedOnceAndNothingElseSpellsIt()
    {
        var all = ObjcSource.AllGlue();
        var literal = new Regex("@?\"DOTNET\"", RegexOptions.IgnoreCase);
        var hits = all.SelectMany(f => literal.Matches(f.Text).Select(_ => f.Path)).ToList();
        // Two spellings, each defined once, both in the identity header: "dotnet" (setWrapper:) and the exact
        // upper-case "DOTNET" the SDK recognises in wrapper_info.type.
        Assert.Equal(new[] { "include/BGSNetIdentity.h", "include/BGSNetIdentity.h" }, hits.Select(h => h.Replace('\\', '/')).ToArray());
        var header = ObjcSource.ReadGlue("include/BGSNetIdentity.h");
        Assert.Matches("#define\\s+BGS_NET_WRAPPER_TYPE\\s+@\"dotnet\"", header);
        Assert.Matches("#define\\s+BGS_NET_WRAPPER_INFO_TYPE\\s+@\"DOTNET\"", header);
        // ... each constant feeds its own registration.
        var bridge = Bridge();
        Assert.Contains("return BGS_NET_WRAPPER_TYPE;", Method(@"-\s*\(NSString \*\)wrapperType"));
        Assert.Contains("info[kBGSNetWrapperInfoTypeKey] = BGS_NET_WRAPPER_INFO_TYPE;", bridge);
    }

    [Fact]
    public void TheTypeStringIsWhatTheSdkRecognises()
    {
        using var fixture = ApiModel.Fixture();
        var sdkType = fixture.RootElement.GetProperty("wrapperInfo").GetProperty("dotnetType").GetString();
        Assert.Matches("#define\\s+BGS_NET_WRAPPER_INFO_TYPE\\s+@\"" + Regex.Escape(sdkType!) + "\"", ObjcSource.ReadGlue("include/BGSNetIdentity.h"));
    }

    // ---- registration before launch (2.3)

    [Fact]
    public void RegistrationIsOneSetWrapperCallInsideEnsureRegistered()
    {
        var all = string.Join("\n", ObjcSource.AllGlue().Select(f => f.Text));
        Assert.Single(Regex.Matches(all, @"\[Bugsee\s+setWrapper:"));
        Assert.Contains("[Bugsee setWrapper:", Method(@"\+\s*\(void\)ensureRegistered"));
        Assert.Contains("dispatch_once", Method(@"\+\s*\(void\)ensureRegistered"));
    }

    [Fact]
    public void RegistrationHappensAtLoadAndAgainBeforeEveryLaunch()
    {
        Assert.Contains("[self ensureRegistered]", Method(@"\+\s*\(void\)load"));

        var launch = Method(@"\+\s*\(void\)launchWithToken:");
        var register = launch.IndexOf("[self ensureRegistered]", StringComparison.Ordinal);
        var sdkLaunch = launch.IndexOf("[Bugsee launchWithToken:", StringComparison.Ordinal);
        Assert.True(register >= 0, "launch helper does not register");
        Assert.True(sdkLaunch > register, "the SDK launch must come after registration");
        // Registered on the caller's thread, not inside the main-thread block.
        var hop = launch.IndexOf("BGSNetRunOnMain(", StringComparison.Ordinal);
        Assert.True(register < hop);
    }

    [Fact]
    public void TheChannelIsStoredFirstInAnAtomicProperty()
    {
        var bridge = Bridge();
        Assert.Matches(@"@property\(atomic, strong, nullable\) id<BGSWrapperChannel> channel;", bridge);
        var body = Method(@"-\s*\(void\)onWrapperChannelAvailable:").Trim();
        Assert.Equal("self.channel = channel;", body);
        // The latest channel wins: the bridge reads it through the wrapper each time, never caches it.
        Assert.Contains("return BGSNetSharedWrapper().channel;", Method(@"\+\s*\(id<BGSWrapperChannel>\)channel"));
    }

    // ---- launch helper (3.4, crash signals)

    [Fact]
    public void LaunchHelperSetsWrapperInfoWithTheTypeAndNoInventedCrashMask()
    {
        var body = Method(@"\+\s*\(NSDictionary<NSString \*, id> \*\)launchOptionsFromOptions:");
        Assert.Contains("result[kBGSNetWrapperInfoKey] = info;", body);
        Assert.Contains("info[kBGSNetWrapperInfoTypeKey] = BGS_NET_WRAPPER_INFO_TYPE;", body);
        // Explicit mask only when the caller supplied one, through the SDK's own exported key symbol.
        Assert.Matches(@"if \(crashSignals != nil\) \{\s*result\[BugseeOptionCaptureCrashSignals\] = crashSignals;\s*\}", body);
        var all = string.Join("\n", ObjcSource.AllGlue().Select(f => f.Text));
        Assert.DoesNotMatch(@"BugseeCrashSignal", all);                 // no enum member chosen here
        Assert.DoesNotMatch(@"crash-signals""", all);                    // key is the SDK symbol, never a string
        // The launch passes the helper's result to the SDK.
        Assert.Contains("[BugseeOptions optionsFrom:launchOptions]", Method(@"\+\s*\(void\)launchWithToken:"));
    }

    [Fact]
    public void WrapperInfoKeysAreTheOnesTheSdkReads()
    {
        using var fixture = ApiModel.Fixture();
        var info = fixture.RootElement.GetProperty("wrapperInfo");
        var bridge = Bridge();
        foreach (var (constant, key) in new[]
                 {
                     ("kBGSNetWrapperInfoKey", "key"), ("kBGSNetWrapperInfoTypeKey", "typeKey"),
                     ("kBGSNetWrapperInfoVersionKey", "versionKey"), ("kBGSNetWrapperInfoBuildKey", "buildKey"),
                 })
        {
            Assert.Contains($"{constant} = @\"{info.GetProperty(key).GetString()}\";", bridge);
        }
    }

    [Fact]
    public void LifecyclePrefixMatchesTheSdkAndIsStrippedOnceWithoutAnEventList()
    {
        using var fixture = ApiModel.Fixture();
        var prefix = fixture.RootElement.GetProperty("lifecycleEventPrefix").GetString();
        var bridge = Bridge();
        Assert.Contains($"kBGSNetLifecyclePrefix = @\"{prefix}\";", bridge);
        var body = Method(@"-\s*\(void\)onLifecycleEvent:");
        Assert.Single(Regex.Matches(body, "substringFromIndex:"));
        Assert.Contains("hasPrefix:kBGSNetLifecyclePrefix", body);
        // Unknown names are forwarded unchanged: the forwarder never looks a name up in a list.
        Assert.DoesNotContain("com.bugsee.lifecycle.", bridge.Replace($"@\"{prefix}\"", string.Empty));
        Assert.DoesNotMatch("isEqualToString:|containsObject:|\\bswitch\\b", body);
    }

    // ---- threading (2.5)

    [Fact]
    public void TheGlueNeverBlocksOnTheMainQueue()
    {
        foreach (var (path, text) in ObjcSource.AllGlue())
        {
            // The only wait that exists is the bounded appearance hop (next test); it is removed from the text before the scan.
            var scan = path.EndsWith("BGSNetBridge.m", StringComparison.Ordinal) ? WithoutTheBoundedHop(text) : text;
            Assert.DoesNotMatch(@"dispatch_sync|dispatch_barrier_sync|dispatch_group_wait|dispatch_semaphore_wait", scan);
            Assert.DoesNotMatch(@"waitUntilDone:\s*(YES|1|true)", scan);
            Assert.DoesNotMatch(@"NSLock|@synchronized|pthread_mutex", scan); // nothing here may block a hop either
        }
    }

    private static string WithoutTheBoundedHop(string text)
    {
        var m = Regex.Match(text, @"static BOOL BGSNetRunOnMainBounded\([^)]*\)\s*\{");
        if (!m.Success) return text;
        var body = ObjcSource.Body(text, @"static BOOL BGSNetRunOnMainBounded\([^)]*\)");
        return text.Remove(m.Index, m.Length + body.Length + 1);
    }

    [Fact]
    public void TheAppearanceHopIsInlineOnMainAndOtherwiseBoundedNeverForever()
    {
        var text = Bridge();
        var body = Regex.Replace(ObjcSource.Body(text, @"static BOOL BGSNetRunOnMainBounded\([^)]*\)"), @"\s+", " ");
        Assert.Contains("[NSThread isMainThread]", body);
        Assert.Contains("dispatch_async(dispatch_get_main_queue()", body);
        Assert.Contains("dispatch_semaphore_wait(", body);
        Assert.DoesNotContain("DISPATCH_TIME_FOREVER", text);
        Assert.DoesNotContain("dispatch_sync", text);
        // a wait inside the hop is always a timed one
        Assert.Matches(@"dispatch_semaphore_wait\(\w+, dispatch_time\(DISPATCH_TIME_NOW,", body);
        // both accessors use it, and nothing else does
        Assert.Contains("BGSNetRunOnMainBounded(", ObjcSource.Body(text, @"\+\s*\(BOOL\)setAppearanceValue:"));
        Assert.Contains("BGSNetRunOnMainBounded(", ObjcSource.Body(text, @"\+\s*\(nullable id\)appearanceValueForName:|\+\s*\(id\)appearanceValueForName:"));
        Assert.Equal(3, Regex.Matches(text, @"BGSNetRunOnMainBounded\(").Count); // the definition and the two accessors
    }

    [Fact]
    public void AppearanceNamesAreRestrictedToReportAndFeedbackAndNeverFormatAnError()
    {
        var body = ObjcSource.Body(Bridge(), @"static BOOL BGSNetThemeNameAllowed\([^)]*\)");
        Assert.Contains("hasPrefix:@\"report\"", body);
        Assert.Contains("hasPrefix:@\"feedback\"", body);
    }

    [Fact]
    public void TheHopRunsInlineOnMainAndAsynchronouslyOtherwise()
    {
        var hop = ObjcSource.Body(Bridge(), @"static void BGSNetRunOnMain\(dispatch_block_t block\)");
        hop = Regex.Replace(hop, @"\s+", string.Empty);
        Assert.Matches(@"if\(\[NSThreadisMainThread\]\)\{block\(\);\}else\{dispatch_async\(dispatch_get_main_queue\(\),block\);\}", hop);
    }

    [Theory]
    [InlineData(@"\+\s*\(void\)launchWithToken:", @"\[Bugsee launchWithToken:")]
    [InlineData(@"\+\s*\(void\)stop:", @"\[Bugsee stop:")]
    [InlineData(@"\+\s*\(void\)showReportDialogWithSummary:", @"\[Bugsee showReportDialog")]
    [InlineData(@"\+\s*\(void\)deleteCollectedDataIncludingIntermediate:", @"\[Bugsee deleteCollectedDataOnDevice:")]
    [InlineData(@"\+\s*\(void\)relaunchWithOptions:", @"\[Bugsee relaunchWithOptions:")]
    [InlineData(@"\+\s*\(void\)captureViewHierarchy", @"\[Bugsee captureViewHierarchy\]")]
    [InlineData(@"\+\s*\(void\)addSecureView:", @"\[Bugsee addSecureView:")]
    [InlineData(@"\+\s*\(void\)removeSecureView:", @"\[Bugsee removeSecureView:")]
    [InlineData(@"\+\s*\(void\)addSecureWebView:", @"\[Bugsee addSecureWebView:")]
    public void EveryEntryPointThatStartsTheSdkOrTouchesUiKitGoesThroughTheHop(string method, string sdkCall)
    {
        Assert.True(SdkCallIsInsideTheHopBlock(Method(method), sdkCall), "the SDK call must be inside the main-thread hop block");
    }

    /// <summary>True when the first BGSNetRunOnMain(^{ ... }) block of <paramref name="body"/> contains the call.</summary>
    private static bool SdkCallIsInsideTheHopBlock(string body, string sdkCall)
    {
        if (!Regex.IsMatch(body, @"BGSNetRunOnMain\(\^"))
        {
            return false;
        }
        return Regex.IsMatch(ObjcSource.Body(body, @"BGSNetRunOnMain\(\^"), sdkCall);
    }

    [Fact]
    public void TheHopBlockCheckRejectsACallThatFollowsTheBlock()
    {
        const string good = "BGSNetRunOnMain(^{ [Bugsee stop:c]; });";
        const string after = "BGSNetRunOnMain(^{ prepare(); });\n[Bugsee stop:c];";
        Assert.True(SdkCallIsInsideTheHopBlock(good, @"\[Bugsee stop:"));
        Assert.False(SdkCallIsInsideTheHopBlock(after, @"\[Bugsee stop:"));
        Assert.False(SdkCallIsInsideTheHopBlock("[Bugsee stop:c];", @"\[Bugsee stop:"));
    }

    [Fact]
    public void NoSdkCallThatNeedsMainIsMadeOutsideTheEntryPoints()
    {
        var bridge = Bridge();
        foreach (var call in new[] { "[Bugsee launchWithToken:", "[Bugsee stop:", "[Bugsee showReportDialog", "[Bugsee deleteCollectedDataOnDevice:" })
        {
            var count = Regex.Matches(bridge, Regex.Escape(call)).Count;
            Assert.True(count >= 1);
        }
        Assert.Equal(2, Regex.Matches(bridge, @"\[Bugsee showReportDialog").Count); // the plain and the summary form, both in one hop
        Assert.Single(Regex.Matches(bridge, @"\[Bugsee launchWithToken:"));
        Assert.Single(Regex.Matches(bridge, @"\[Bugsee stop:"));
    }

    // ---- privacy (1.6)

    [Fact]
    public void TheGlueWritesNoLogsAndFormatsNoErrorText()
    {
        foreach (var (path, text) in ObjcSource.AllGlue())
        {
            Assert.DoesNotMatch(@"NSLog|os_log|printf|NSLogv|NSError|localizedDescription|localizedFailureReason|userInfo|\[exception (reason|description|name)\]|\.reason\b", text);
            _ = path;
        }
    }

    // ---- wrapper behaviours the workbook asks for

    [Fact]
    public void ReportHooksAlwaysCompleteOnceAndSkipTheRuntimeWhenTerminating()
    {
        var forward = Method(@"-\s*\(void\)forwardReport:");
        Assert.Contains("BGSNetOnceCallback(completion)", forward);
        Assert.Matches(@"if \(terminating \|\| !\[delegate respondsToSelector:selector\]\) \{\s*done\(\);\s*return;", forward);
        Assert.Matches(@"@catch \(NSException \*exception\) \{\s*done\(\);", forward);
        // The claim is one atomic exchange of the flag to 1, true only if it was 0 (the original body, unmodified).
        Assert.Matches(@"^\s*return atomic_exchange\(&once->_fired, 1\) == 0;\s*$", ObjcSource.Body(Bridge(), @"static BOOL BGSNetClaim\(BGSNetOnce \*once\)"));
    }

    [Fact]
    public void DataRequestsAlwaysAnswerExactlyOnce()
    {
        var body = Method(@"-\s*\(void\)requestDataWithType:");
        Assert.Contains("BGSNetClaim(once)", body);
        Assert.Matches(@"if \(!\[delegate respondsToSelector:@selector\(requestDataWithType:reply:\)\]\) \{\s*reply\(nil\);", body);
        Assert.Matches(@"@catch \(NSException \*exception\) \{\s*reply\(nil\);", body);
    }

    [Fact]
    public void DataRequestsReachTheDelegateOnMainAndTheGlueNeverAnswersForIt()
    {
        var body = Method(@"-\s*\(void\)requestDataWithType:");
        Assert.True(SdkCallIsInsideTheHopBlock(body, @"\[delegate requestDataWithType:dataType reply:reply\]"), "delegate call outside the main hop");
        // The SDK bounds the request itself and counts silent wrappers; a glue-side timer would hide them.
        Assert.DoesNotContain("dispatch_after", Bridge());
        Assert.DoesNotContain("Watchdog", Bridge());
    }

    [Fact]
    public void SecureRectanglesPassOnlyNSDataAndNeverThrow()
    {
        var body = Method(@"-\s*\(NSData \*\)secureRectanglesForDisplay:");
        Assert.Contains("isKindOfClass:[NSData class]", body);
        Assert.Contains("@catch", body);
        // SDK contract: nil clears the published rectangles; only an exception or a
        // non-NSData answer keeps them. A failure must never be turned into nil.
        var catchBlock = Regex.Match(body, @"@catch \(NSException \*exception\) \{(?<b>.*?)\}", RegexOptions.Singleline).Groups["b"].Value;
        Assert.DoesNotMatch(@"return\s+nil\s*;", catchBlock);
        Assert.Matches(@"return\s+\(NSData \*\)\(id\)\[NSNull null\]\s*;", catchBlock);
        Assert.Matches(@"return\s+\(NSData \*\)\(id\)\[NSNull null\]\s*;", body.Replace(catchBlock, ""));
        Assert.Contains("little-endian int32", Paths.ReadBinding("glue/include/BGSNetBridge.h"));
    }

    [Fact]
    public void KeepPreviousNeedsNoUnsafeCastBecauseTheDelegateAnswerIsDeclaredObject()
    {
        Assert.Contains("- (nullable id)secureRectanglesForDisplay:", Paths.ReadBinding("glue/include/BGSNetBridge.h"));
        var api = Paths.ReadBinding("ApiDefinition.cs");
        Assert.Matches(@"NSObject SecureRectangles \(nint display\);", api);
        Assert.DoesNotMatch(@"NSData SecureRectangles", api);
    }

    [Fact]
    public void IdentityRefinementDropsNonStringContext()
    {
        var body = Method(@"\+\s*\(void\)refineIdentityWithBuild:");
        Assert.Contains("[key isKindOfClass:[NSString class]] && [value isKindOfClass:[NSString class]]", body);
        Assert.DoesNotContain("description", body);
        Assert.DoesNotContain("stringWithFormat", body);
    }

    [Fact]
    public void NoVersionOtherThanTheWrapperPlaceholderIsHandCopiedIntoTheGlue()
    {
        var all = string.Join("\n", ObjcSource.AllGlue().Select(f => f.Text));
        Assert.DoesNotMatch(@"7\.1\.0|7\.0\.0", all);
    }
}
