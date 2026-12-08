using System;
using System.Linq;
using BugseePlugin.Internal.Adapters.Droid;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Reports;
using Xunit;

namespace BugseePlugin.Tests.Adapters.Android;

/// <summary>Every name and constant the adapter relies on is checked against a fixture extracted from the pinned SDK source.</summary>
public class AndroidNativeNamesTests
{
    [Fact]
    public void ManagedLogLevelsAreExactlyTheSdkConstants()
    {
        var sdk = NamesFixture.Of("LogLevel");
        Assert.Equal(sdk.OrderBy(x => x), Enum.GetValues<LogLevel>().Select(AndroidNativeNames.LogLevel).OrderBy(x => x));
    }

    [Fact]
    public void TheFixtureHeaderAppearsVerbatimInTheExtractScript()
    {
        var script = System.IO.File.ReadAllText(NamesFixture.ScriptPath);
        var header = System.IO.File.ReadAllLines(NamesFixture.Path).Take(2).ToList();
        Assert.All(header, line => Assert.StartsWith("# ", line));
        foreach (var line in header)
        {
            Assert.Contains("\"" + line + "\"", script);
        }
    }

    [Fact]
    public void ManagedLogSourcesAreAllKnownToTheSdk()
    {
        var sdk = NamesFixture.Of("LogSource");
        foreach (var source in Enum.GetValues<LogSource>())
        {
            Assert.Contains(AndroidNativeNames.LogSource(source), sdk);
        }
    }

    [Fact]
    public void BreadcrumbLevelsMapToTheSdkConstantsAndUnknownIsNull()
    {
        var sdk = NamesFixture.Of("BreadcrumbLevel");
        foreach (var name in BreadcrumbLevelTable.ManagedNames)
        {
            Assert.Contains(AndroidNativeNames.BreadcrumbLevel(name), sdk);
            Assert.Contains(AndroidNativeNames.BreadcrumbLevel(name.ToUpperInvariant()), sdk);
        }
        Assert.Null(AndroidNativeNames.BreadcrumbLevel("verbose"));
        Assert.Null(AndroidNativeNames.BreadcrumbLevel(null));
    }

    [Fact]
    public void NetworkStageTableEqualsTheSdkEnum()
    {
        var sdk = NamesFixture.Of("NetworkEventStage").Select(x => x.Split('=')).Select(p => (p[0], p[1])).ToList();
        Assert.Equal(sdk, AndroidNetworkStages.All.ToList());
    }

    [Theory]
    [InlineData("before", "before")]
    [InlineData("RequestStarted", "before")]
    [InlineData("REQUESTCOMPLETED", "complete")]
    [InlineData("websocket", "websocket")]
    public void StageResolvesBothSpellings(string input, string wire)
    {
        Assert.True(AndroidNetworkStages.TryResolve(input, out var resolved));
        Assert.Equal(wire, resolved);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("started")]
    public void UnknownStageIsRejected(string? input) => Assert.False(AndroidNetworkStages.TryResolve(input, out _));

    [Fact]
    public void ViewHierarchyContractMatchesTheSdk()
    {
        var type = NamesFixture.Of("DataRequestType").Single(x => x.StartsWith("VIEW_HIERARCHY=")).Split('=')[1];
        var budget = int.Parse(NamesFixture.Of("DataRequestType").Single(x => x.StartsWith("VIEW_HIERARCHY_TIMEOUT_MS=")).Split('=')[1]);
        Assert.Equal(AndroidDataRequestRouter.ViewHierarchyType, type);
        Assert.Equal(AndroidDataRequestRouter.BudgetMillis, budget);
    }

    [Fact]
    public void ReportThreadAndTimestampConstantsMatchTheSdk()
    {
        var thread = NamesFixture.Of("ReportThread").Single().Split('=')[1];
        var now = long.Parse(NamesFixture.Of("ChannelConstant").Single().Split('=')[1]);
        Assert.Equal(ReportHandlerPolicy.AndroidLiveThreadName, thread);
        Assert.Equal(ChannelConstants.TimestampNow, now);
    }

    [Fact]
    public void ProbeMethodNamesAndCountsAreTheSdksChannelMethods()
    {
        var sdk = NamesFixture.Of("ChannelMethod");
        Assert.Contains(AndroidChannelCapabilityProbe.LogMethod + "/" + AndroidChannelCapabilityProbe.TimestampedLogParameterCount, sdk);
        Assert.Contains(AndroidChannelCapabilityProbe.CurrentTimeMillisMethod + "/0", sdk);
        Assert.Contains(AndroidChannelCapabilityProbe.AddBreadcrumbMethod + "/" + AndroidChannelCapabilityProbe.BreadcrumbFlagParameterCount, sdk);
        Assert.Contains(AndroidChannelCapabilityProbe.OnWrapperReadyMethod + "/0", sdk);
    }
}
