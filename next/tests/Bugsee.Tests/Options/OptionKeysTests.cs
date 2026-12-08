using System.Linq;
using BugseePlugin.Internal.Options;
using BugseePlugin.Internal.Safety;
using Xunit;

namespace BugseePlugin.Tests.Options;

/// <summary>
/// 9.1/9.5/9.6: every constant is checked against the pinned SDKs. Android: the key literals extracted from the 7.7.0
/// source (Options.java, NdkOptions.java, OptionsDescriptors.java at tag v7.7.0). iOS: the options manifest published
/// for 7.2.0 (https://download.bugsee.com/sdk/options/ios/7.2.0.json, 72 options). "wrapper_info" is not in the
/// manifest and is checked against the source citations in ios-7.2.0-wrapper-info.txt.
/// </summary>
public class OptionKeysTests
{
    private static readonly OptionKey[] Prefixed = OptionKeys.All.Where(k => k.Key.StartsWith(OptionKeys.Prefix)).ToArray();

    [Fact]
    public void FixturesLoadAndLookRight()
    {
        Assert.Equal(72, OptionFixtures.Ios.Count);
        Assert.True(OptionFixtures.Android.Count(a => a.Section == "core") >= 78);
        Assert.Equal(3, OptionFixtures.Android.Count(a => a.Section == "ndk"));
        Assert.Equal(3, OptionFixtures.Android.Count(a => a.Section == "hidden"));
    }

    /// <summary>Android 7.7.0 adds <c>detect.exit.memory_limit</c> (default true: Android 17 Memory Limiter kills are reported as
    /// AppExit::MemoryLimit when exit detection runs). The wrapper's key table must know it, or SetCustomOption drops it as unknown.</summary>
    [Fact]
    public void TheAndroidMemoryLimitExitKeyIsRegisteredAndAndroidOnly()
    {
        var key = OptionKeys.All.SingleOrDefault(k => k.Key == "com.bugsee.option.detect.exit.memory_limit");
        Assert.NotNull(key);
        Assert.Equal(OptionValueType.Boolean, key!.ValueType);
        Assert.True(key.IsAcceptedBy(NativePlatform.Android));
        Assert.False(key.IsAcceptedBy(NativePlatform.Ios));
    }

    [Fact]
    public void RegistryIsNotEmptyAndKeysAreUnique()
    {
        Assert.True(OptionKeys.All.Count > 30);
        Assert.Equal(OptionKeys.All.Count, OptionKeys.All.Select(k => k.Key).Distinct().Count());
    }

    [Fact]
    public void EveryPrefixedConstantOccursInThePinnedSdkOfEveryPlatformItClaims()
    {
        var android = OptionFixtures.Android.ToDictionary(a => a.Key);
        var ios = OptionFixtures.Ios.ToDictionary(i => i.Key);
        foreach (var k in Prefixed)
        {
            if (k.IsAcceptedBy(NativePlatform.Android))
            {
                Assert.True(android.ContainsKey(k.Key), "not in Android 7.7.0: " + k.Key);
            }
            if (k.IsAcceptedBy(NativePlatform.Ios))
            {
                Assert.True(ios.ContainsKey(k.Key), "not in the iOS 7.2.0 manifest: " + k.Key);
            }
        }
    }

    [Fact]
    public void ThePlatformFlagsAreNotMoreModestThanTheSdks()
    {
        // The other direction: a key the SDK accepts must not be marked as rejected on that platform, or the gate
        // would drop a working option (9.6.3).
        var android = OptionFixtures.Android.Select(a => a.Key).ToHashSet();
        var ios = OptionFixtures.Ios.Select(i => i.Key).ToHashSet();
        foreach (var k in Prefixed)
        {
            Assert.Equal(android.Contains(k.Key), k.IsAcceptedBy(NativePlatform.Android));
            Assert.Equal(ios.Contains(k.Key), k.IsAcceptedBy(NativePlatform.Ios));
        }
    }

    [Fact]
    public void AndroidModuleMatchesWhichSectionRegistersTheKey()
    {
        var android = OptionFixtures.Android.ToDictionary(a => a.Key);
        foreach (var k in Prefixed.Where(k => k.IsAcceptedBy(NativePlatform.Android)))
        {
            var expected = android[k.Key].Section == "ndk" ? AndroidModule.Ndk : AndroidModule.Core;
            Assert.True(expected == k.AndroidModule, "module mismatch: " + k.Key);
        }
        Assert.All(Prefixed.Where(k => !k.IsAcceptedBy(NativePlatform.Android)), k => Assert.Equal(AndroidModule.None, k.AndroidModule));
    }

    [Fact]
    public void ValueTypesMatchTheSdks()
    {
        var android = OptionFixtures.Android.ToDictionary(a => a.Key);
        var ios = OptionFixtures.Ios.ToDictionary(i => i.Key);
        foreach (var k in Prefixed)
        {
            if (android.TryGetValue(k.Key, out var a))
            {
                Assert.True(OptionFixtures.ParseType(a.Type) == k.ValueType, "Android type mismatch: " + k.Key);
            }
            if (ios.TryGetValue(k.Key, out var i))
            {
                Assert.True(OptionFixtures.ParseType(i.Type) == k.ValueType, "iOS type mismatch: " + k.Key);
            }
        }
    }

    [Fact]
    public void HiddenFlagMatchesTheSdks()
    {
        var android = OptionFixtures.Android.ToDictionary(a => a.Key);
        var ios = OptionFixtures.Ios.ToDictionary(i => i.Key);
        foreach (var k in Prefixed)
        {
            var hiddenOnAndroid = android.TryGetValue(k.Key, out var a) && a.Section == "hidden";
            var hiddenOnIos = ios.TryGetValue(k.Key, out var i) && i.Hidden;
            Assert.Equal(hiddenOnAndroid || hiddenOnIos, k.Hidden);
        }
        // The only hidden iOS entry is $$ENDPOINT; $$WRAPPER and $$DEBUG exist on Android only (iOS has wrapper_info).
        Assert.Equal(new[] { "com.bugsee.option.$$ENDPOINT" }, OptionFixtures.Ios.Where(i => i.Hidden).Select(i => i.Key));
        Assert.False(OptionKeys.HiddenWrapper.IsAcceptedBy(NativePlatform.Ios));
        Assert.False(OptionKeys.HiddenDebug.IsAcceptedBy(NativePlatform.Ios));
        Assert.True(OptionKeys.HiddenEndpoint.IsAcceptedBy(NativePlatform.Ios));
    }

    [Fact]
    public void KeysAreTheLiteralStringsTheSdksUse()
    {
        Assert.Equal("com.bugsee.option.$$ENDPOINT", OptionKeys.HiddenEndpoint.Key);
        Assert.Equal("com.bugsee.option.$$WRAPPER", OptionKeys.HiddenWrapper.Key);
        Assert.Equal("com.bugsee.option.$$DEBUG", OptionKeys.HiddenDebug.Key);
        Assert.Equal("com.bugsee.option.capture.crash-signals", OptionKeys.CaptureCrashSignals.Key);
    }

    [Fact]
    public void WrapperInfoConstantsMatchTheCitedIosSource()
    {
        // whole, non-comment rows: a substring check would accept a truncated literal ("DOT" in "DOTNET")
        var rows = System.IO.File.ReadAllLines(OptionFixtures.WrapperInfoPath)
            .Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")).ToArray();
        Assert.Contains("key " + OptionKeys.WrapperInfo.Key, rows);
        Assert.Contains("type-field " + OptionKeys.WrapperInfoType, rows);
        Assert.Contains("version-field " + OptionKeys.WrapperInfoVersion, rows);
        Assert.Contains("build-field " + OptionKeys.WrapperInfoBuild, rows);
        Assert.Contains("type-value " + OptionKeys.WrapperInfoTypeDotNet, rows);
        // not a manifest entry; iOS only
        Assert.DoesNotContain(OptionFixtures.Ios, i => i.Key == OptionKeys.WrapperInfo.Key);
        Assert.False(OptionKeys.WrapperInfo.IsAcceptedBy(NativePlatform.Android));
    }

    [Fact]
    public void CrashSignalsIsSharedButAndroidNeedsTheNdkModule()
    {
        Assert.Equal(OptionPlatforms.Both, OptionKeys.CaptureCrashSignals.Platforms);
        Assert.Equal(AndroidModule.Ndk, OptionKeys.CaptureCrashSignals.AndroidModule);
        Assert.Equal(OptionPlatforms.Ios, OptionKeys.CaptureCrashHandlerType.Platforms);
    }

    [Fact]
    public void MaxDataSizeIsSharedWithoutAssumingEqualDefaults()
    {
        // 9.6.2: shared, but the SDKs' defaults differ per platform. The registry carries no default at all.
        Assert.Equal(OptionPlatforms.Both, OptionKeys.MaxDataSize.Platforms);
        Assert.DoesNotContain(typeof(OptionKey).GetProperties(), p => p.Name.Contains("Default"));
    }
}
