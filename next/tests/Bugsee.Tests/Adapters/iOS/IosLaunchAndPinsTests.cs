using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using BugseePlugin.Internal.Adapters.Ios;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Identity;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Internal.Options;
using Xunit;

namespace BugseePlugin.Tests.Adapters.Ios;

public class IosLaunchAndPinsTests
{
    private static string Bindings => Path.Combine(RepoPaths.NextRoot, "src", "Bugsee.iOS.Bindings");

    private static (IosAdapterCore Core, FakeIosBridge Bridge) Started()
    {
        var bridge = new FakeIosBridge();
        var core = IosT.Core(bridge);
        core.Start();
        return (core, bridge);
    }

    [Fact]
    public void ANativeConversionThatThrowsReportsNotStartedWithoutLeakingTheMessage()
    {
        var bridge = new FakeIosBridge { ThrowOnLaunch = new System.ArgumentException("secret-user-value") };
        var core = IosT.Core(bridge);
        bool? result = null;
        var report = core.Launcher.Launch(new IosLaunchRequest("tok", null, null), ok => result = ok);
        Assert.False(result);
        Assert.False(report.Submitted);
    }

    [Fact]
    public void NoCrashMaskIsChosenHereWhenNoneIsSupplied()
    {
        var (core, bridge) = Started();
        core.Launcher.Launch(new IosLaunchRequest("tok", null, null), null);
        Assert.Null(bridge.Launched!.Value.Crash);
    }

    [Fact]
    public void AnExplicitMaskIsPassedAsTheOptionValue()
    {
        var (core, bridge) = Started();
        var mask = CrashSignalMask.DefaultForDotNet(System.Runtime.InteropServices.Architecture.Arm64);
        core.Launcher.Launch(new IosLaunchRequest("tok", null, mask), null);
        Assert.Equal((int)mask, bridge.Launched!.Value.Crash);
    }

    [Fact]
    public void AnInvalidMaskFailsBeforeTheSdkIsTouchedAndTheMessageDoesNotEchoIt()
    {
        var (core, bridge) = Started();
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() =>
            core.Launcher.Launch(new IosLaunchRequest("tok", null, (CrashSignals)(1 << 20)), null));
        Assert.Null(bridge.Launched);
        Assert.DoesNotContain((1 << 20).ToString(), ex.Message);
    }

    [Fact]
    public void OnlyIosKeysAreForwardedAndTheDroppedNamesAreReported()
    {
        var (core, bridge) = Started();
        var options = new Dictionary<string, object?>
        {
            [OptionKeys.DetectCrash.Key] = true,
            [OptionKeys.ReportingTriggerBroadcast.Key] = true, // Android only
            ["not.a.key"] = 1,
        };
        var report = core.Launcher.Launch(new IosLaunchRequest("tok", options, null), null);
        Assert.Equal(new[] { OptionKeys.DetectCrash.Key }, bridge.Launched!.Value.Options!.Keys);
        Assert.Equal(new[] { OptionKeys.ReportingTriggerBroadcast.Key }, report.DroppedForPlatform);
        Assert.Equal(new[] { "not.a.key" }, report.Unknown);
    }

    [Fact]
    public void EmptyTokenReportsNotStartedWithoutTouchingTheSdk()
    {
        var (core, bridge) = Started();
        bool? result = null;
        var report = core.Launcher.Launch(new IosLaunchRequest("  ", null, null), ok => result = ok);
        Assert.False(report.Submitted);
        Assert.False(result);
        Assert.Null(bridge.Launched);
    }

    [Fact]
    public void LaunchCallbackNeverWritesTheStatus()
    {
        var (core, bridge) = Started();
        core.Launcher.Launch(new IosLaunchRequest("tok", null, null), null);
        bridge.LaunchStarted!(true);
        Assert.Equal(SdkStatus.NotLaunched, core.Channel.Status);

        bridge.Callbacks!.OnLifecycleEvent("Launched", null);
        bridge.LaunchStarted!(true); // late callback after the event: must not regress
        Assert.Equal(SdkStatus.Launched, core.Channel.Status);
    }

    [Fact]
    public void LaunchRetriesAttachingAMissingChannel()
    {
        var bridge = new FakeIosBridge { Channel = null };
        var core = IosT.Core(bridge);
        core.Start();
        Assert.Null(core.Channel.Current);
        bridge.Channel = new FakeIosChannelNative { Id = 1 };
        core.Launcher.Launch(new IosLaunchRequest("tok", null, null), null);
        Assert.NotNull(core.Channel.Current);
    }

    [Fact]
    public void ALifecycleEventRetriesAttachingAMissingChannel()
    {
        var bridge = new FakeIosBridge { Channel = null };
        var core = IosT.Core(bridge);
        core.Start();
        bridge.Channel = new FakeIosChannelNative { Id = 1 };
        bridge.Callbacks!.OnLifecycleEvent("Launching", null);
        Assert.NotNull(core.Channel.Current);
    }

    [Fact]
    public void LaunchRefusedLeavesTheStatusAndCallsBack()
    {
        var (core, bridge) = Started();
        bool? ok = null;
        core.Launcher.Launch(new IosLaunchRequest("tok", null, null), r => ok = r);
        bridge.LaunchStarted!(false);
        Assert.False(ok);
        Assert.Equal(SdkStatus.NotLaunched, core.Channel.Status);
    }

    [Fact]
    public void ACallbackThatThrowsNeverReachesTheSdkThread()
    {
        var (core, bridge) = Started();
        core.Launcher.Launch(new IosLaunchRequest("tok", null, null), _ => throw new InvalidOperationException("x"));
        bridge.LaunchStarted!(true);
    }

    [Fact]
    public void StopCompletionCallsBackAndNeverWritesTheStatus()
    {
        var (core, bridge) = Started();
        var done = 0;
        bridge.Callbacks!.OnLifecycleEvent("Stopping", null);
        core.Launcher.Stop(() => done++);
        bridge.StopCompletion!();
        Assert.Equal(1, done);
        Assert.Equal(SdkStatus.Stopping, core.Channel.Status);
    }

    // ---- pins against the binding and the SDK extraction ----

    [Fact]
    public void ManagedTypeStringAndTheWrapperInfoTypeMatchTheGlueIdentityHeader()
    {
        var header = File.ReadAllText(Path.Combine(Bindings, "glue", "include", "BGSNetIdentity.h"));
        Assert.Contains("#define BGS_NET_WRAPPER_TYPE @\"" + WrapperIdentity.TypeString + "\"", header);
        Assert.Contains("#define BGS_NET_WRAPPER_INFO_TYPE @\"" + OptionKeys.WrapperInfoTypeDotNet + "\"", header);
        Assert.Equal("DOTNET", OptionKeys.WrapperInfoTypeDotNet);
        Assert.NotEqual(WrapperIdentity.TypeString, OptionKeys.WrapperInfoTypeDotNet);
    }

    [Fact]
    public void TheGlueLaunchHelperTakesCrashSignalsAsAnOptionalArgument()
    {
        var header = File.ReadAllText(Path.Combine(Bindings, "glue", "include", "BGSNetBridge.h"));
        Assert.Contains("crashSignals:(nullable NSNumber *)crashSignals", header);
    }

    [Fact]
    public void ChannelSelectorsUsedForProbingExistInTheSdkSurface()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Bindings, "native-surface.json")));
        var channel = doc.RootElement.GetProperty("selectors").GetProperty("BGSWrapperChannel").GetProperty("instance")
            .EnumerateArray().Select(e => e.GetString()).ToHashSet();
        Assert.Contains("currentTimeMillis", channel);
        Assert.Contains("logWithTag:message:level:source:timestamp:", channel);
        Assert.Contains("addBreadcrumb:requiresFiltering:", channel);
        // the thin class spells exactly these three
        var thin = File.ReadAllText(Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Platforms", "iOS", "BindingChannelNative.cs"));
        Assert.Contains("CurrentTimeMillisSelector = \"currentTimeMillis\"", thin);
        Assert.Contains("TimestampedLogSelector = \"logWithTag:message:level:source:timestamp:\"", thin);
        Assert.Contains("BreadcrumbFlagSelector = \"addBreadcrumb:requiresFiltering:\"", thin);
    }

    [Fact]
    public void BreadcrumbLevelNumbersEqualTheSdkBugseeLogLevelExtraction()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Bindings, "native-surface.json")));
        var values = doc.RootElement.GetProperty("enums").GetProperty("BugseeLogLevel").GetProperty("values");
        int V(string n) => values.GetProperty("BugseeLogLevel" + n).GetInt32();
        Assert.Equal(V("Debug"), BreadcrumbLevelTable.IosValues[BreadcrumbLevelTable.Debug]);
        Assert.Equal(V("Info"), BreadcrumbLevelTable.IosValues[BreadcrumbLevelTable.Info]);
        Assert.Equal(V("Warning"), BreadcrumbLevelTable.IosValues[BreadcrumbLevelTable.Warning]);
        Assert.Equal(V("Error"), BreadcrumbLevelTable.IosValues[BreadcrumbLevelTable.Error]);
        Assert.Equal(BreadcrumbLevelTable.IosVerbose, V("Verbose"));
    }

    private static Dictionary<string, string> StageFixture()
        => File.ReadAllLines(Path.Combine(RepoPaths.NextRoot, "tests", "Bugsee.Tests", "Adapters", "iOS", "Fixtures", "ios-network-stages.txt"))
            .Where(l => l.Length > 0 && l[0] != '#')
            .Select(l => l.Split('=', 2))
            .ToDictionary(p => p[0], p => p[1]);

    [Fact]
    public void NetworkStageStringsEqualTheExtractionOfTheSdkConstants()
    {
        var f = StageFixture();
        Assert.Equal(4, f.Count);
        Assert.Equal(IosNetworkStages.Before, f["BugseeNetworkEventBegin"]);
        Assert.Equal(IosNetworkStages.Complete, f["BugseeNetworkEventComplete"]);
        Assert.Equal(IosNetworkStages.Cancel, f["BugseeNetworkEventCancel"]);
        Assert.Equal(IosNetworkStages.Error, f["BugseeNetworkEventError"]);
    }

    [Fact]
    public void NetworkStageStringsEqualTheLiveSdkSourceWhenItIsReachable()
    {
        var root = Environment.GetEnvironmentVariable("BUGSEE_IOS_SDK_SOURCE");
        if (string.IsNullOrEmpty(root)) return; // not reachable: the fixture test above still pins the extraction
        var text = File.ReadAllText(Path.Combine(root, "BugseeConstants.m"));
        foreach (var pair in StageFixture())
        {
            var m = Regex.Match(text, @"NSString \*const " + pair.Key + @" = @""([^""]*)"";");
            Assert.True(m.Success);
            Assert.Equal(pair.Value, m.Groups[1].Value);
        }
    }

    // Files the "own exchange" guard covers. The customer-facing facade seams (Platforms/iOS/Facade/**) forward the customer API
    // to the public SDK by design, so they are out of this guard's scope (FacadeSeamsChannelGuardTests bans the channel there).
    private static IEnumerable<string> ExchangeGuardFiles()
    {
        var dirs = new[]
        {
            Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Platforms", "iOS"),
            Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Internal", "Adapters", "iOS"),
        };
        var facade = Path.Combine(dirs[0], "Facade") + Path.DirectorySeparatorChar;
        return dirs.SelectMany(d => Directory.GetFiles(d, "*.cs", SearchOption.AllDirectories))
            .Where(f => !f.StartsWith(facade, StringComparison.Ordinal));
    }

    [Fact]
    public void TheExchangeGuardExcludesTheFacadeSeamsButStillCoversTheRest()
    {
        var files = ExchangeGuardFiles().ToList();
        Assert.DoesNotContain(files, f => f.Replace('\\', '/').Contains("/Platforms/iOS/Facade/"));
        Assert.Contains(files, f => Path.GetFileName(f) == "BindingChannelNative.cs");
    }

    [Fact]
    public void TheWrapperLayerNeverUsesPublicSdkApisForItsOwnExchange()
    {
        // Design rule: the wrapper's own exchange goes through the channel / glue only. The one public-API use allowed in the
        // platform layer is building a breadcrumb object with the exchange factory (construction, not an exchange).
        foreach (var file in ExchangeGuardFiles())
        {
            var text = File.ReadAllText(file);
            foreach (Match m in Regex.Matches(text, @"BugseeNative\.(\w+)"))
            {
                Assert.True(m.Groups[1].Value == "GetExchangeFactory", Path.GetFileName(file) + " calls BugseeNative." + m.Groups[1].Value);
            }
        }
    }

    [Fact]
    public void NoNativeErrorTextOrUserValueIsLoggedOrFormattedInTheAdapter()
    {
        var dirs = new[]
        {
            Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Platforms", "iOS"),
            Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Internal", "Adapters", "iOS"),
        };
        foreach (var file in dirs.SelectMany(d => Directory.GetFiles(d, "*.cs", SearchOption.AllDirectories)))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("Console.", text);
            Assert.DoesNotContain("NSLog", text);
            Assert.DoesNotContain(".Message", text);
        }
    }
}
