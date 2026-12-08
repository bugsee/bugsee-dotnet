using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using BugseePlugin.Internal.Lifecycle;
using Xunit;

namespace BugseePlugin.Tests.Lifecycle;

public class LifecycleDispatcherTests
{
    private const string P = "com.bugsee.lifecycle.";

    // Android v7.6.1 LifecycleEvents.java set (16). iOS 7.1.0 has 15 constants per the sync report; which is missing is unverified.
    private static readonly string[] ExtractedNames =
    {
        "Launching", "Launched", "Stopping", "Stopped", "BlackoutEnded", "BlackoutStarted",
        "RelaunchedAfterCrash", "BeforeReportShown", "AfterReportShown", "BeforeReportUploaded",
        "AfterReportUploaded", "BeforeReportAssembled", "AfterReportAssembled", "ReportAssemblyFailed",
        "ReportUploadFailedWithFutureRetry", "ReportUploadFailed",
    };

    [Fact]
    public void NamesMatchTheExtractedList()
    {
        Assert.Equal(ExtractedNames.OrderBy(x => x), LifecycleEventNames.All.OrderBy(x => x));
        Assert.Equal("com.bugsee.lifecycle.", LifecycleEventNames.Prefix);
    }

    /// <summary>Optional live check: set BUGSEE_ANDROID_LIFECYCLE_FILE / BUGSEE_IOS_SPI_FILE to the SDK sources.</summary>
    [Theory]
    [InlineData("BUGSEE_ANDROID_LIFECYCLE_FILE")]
    [InlineData("BUGSEE_IOS_SPI_FILE")]
    public void NamesMatchTheLiveSdkSourceWhenAvailable(string envVar)
    {
        var path = Environment.GetEnvironmentVariable(envVar);
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return; // not available: the fixture test above still runs
        var found = Regex.Matches(File.ReadAllText(path), "com\\.bugsee\\.lifecycle\\.([A-Za-z]+)")
            .Select(m => m.Groups[1].Value).Distinct().OrderBy(x => x).ToArray();
        Assert.Equal(LifecycleEventNames.All.OrderBy(x => x), found);
    }

    [Fact]
    public void StripsThePrefixExactlyOnce()
    {
        Assert.Equal("Launched", LifecycleDispatcher.Classify(P + "Launched", null).Name);
        Assert.Equal(P + "Launched", LifecycleDispatcher.Classify(P + P + "Launched", null).Name);
    }

    [Fact]
    public void NameWithoutPrefixIsForwardedUnchanged()
    {
        var e = LifecycleDispatcher.Classify("SomethingElse", null);
        Assert.Equal("SomethingElse", e.Name);
        Assert.False(e.IsKnown);
        Assert.Null(e.StatusChange);
    }

    [Fact]
    public void UnknownNewerEventIsStillForwardedToSubscribers()
    {
        var d = new LifecycleDispatcher();
        var seen = new List<LifecycleEvent>();
        d.Subscribe(seen.Add);
        d.OnLifecycleEvent(P + "FutureEvent", "payload");
        var e = Assert.Single(seen);
        Assert.Equal("FutureEvent", e.Name);
        Assert.False(e.IsKnown);
        Assert.Equal("payload", e.Data);
    }

    [Fact]
    public void NullNameDoesNotThrow()
    {
        var e = LifecycleDispatcher.Classify(null, null);
        Assert.Equal(string.Empty, e.Name);
    }

    [Theory]
    [InlineData("Launching", "Launching")]
    [InlineData("Launched", "Launched")]
    [InlineData("Stopping", "Stopping")]
    [InlineData("Stopped", "Stopped")]
    public void TheFourTransitionsMapToStatus(string name, string expectedName)
    {
        var expected = System.Enum.Parse<SdkStatus>(expectedName);
        Assert.Equal(expected, LifecycleDispatcher.Classify(P + name, null).StatusChange);
    }

    [Fact]
    public void EverythingElseReportsNoStatusChange()
    {
        var transitions = new[] { "Launching", "Launched", "Stopping", "Stopped" };
        foreach (var name in LifecycleEventNames.All.Except(transitions))
        {
            Assert.Null(LifecycleDispatcher.Classify(P + name, "id").StatusChange);
        }
        Assert.Null(LifecycleDispatcher.Classify(P + "FutureEvent", null).StatusChange);
    }

    [Fact]
    public void ReportIdCarryingEventsExposeTheIdOnlyWhenItIsANonEmptyString()
    {
        foreach (var name in LifecycleEventNames.ReportIdCarrying)
        {
            Assert.Equal("r-1", LifecycleDispatcher.Classify(P + name, "r-1").ReportId);
            Assert.Null(LifecycleDispatcher.Classify(P + name, "").ReportId);
            Assert.Null(LifecycleDispatcher.Classify(P + name, 42).ReportId);
            Assert.Null(LifecycleDispatcher.Classify(P + name, null).ReportId);
        }
        Assert.Equal(7, LifecycleEventNames.ReportIdCarrying.Count);
    }

    [Theory]
    [InlineData("BeforeReportShown")]
    [InlineData("AfterReportShown")]
    [InlineData("Launched")]
    [InlineData("BlackoutStarted")]
    public void OtherEventsNeverExposeAReportId(string name)
    {
        Assert.Null(LifecycleDispatcher.Classify(P + name, "request-or-nothing").ReportId);
    }

    [Fact]
    public void RelaunchedAfterCrashIsNotAReport()
    {
        var e = LifecycleDispatcher.Classify(P + "RelaunchedAfterCrash", "anything");
        Assert.True(e.IsKnown);
        Assert.Null(e.ReportId);
        Assert.Null(e.StatusChange);
    }

    [Fact]
    public void NoApiClaimsAReportExistsFromAnEvent()
    {
        // The non-API of workbook 4.7: nothing in the lifecycle types may offer "a report exists" semantics.
        var bad = new Regex("(Has|Is|Proves?|Exists?|Confirm)\\w*Report|Report\\w*(Exist|Proof|Prove|Confirm|Present|Available)", RegexOptions.IgnoreCase);
        var types = new[] { typeof(LifecycleEvent), typeof(LifecycleDispatcher), typeof(LifecycleEventNames) };
        foreach (var t in types)
        {
            foreach (var m in t.GetMembers(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                Assert.False(bad.IsMatch(m.Name), $"{t.Name}.{m.Name} suggests an event proves a report");
            }
        }
    }

    [Fact]
    public void ThrowingSubscriberDoesNotReachNativeOrStopOthers()
    {
        var d = new LifecycleDispatcher();
        var order = new List<string>();
        d.Observer = _ => order.Add("observer");
        d.Subscribe(_ => throw new InvalidOperationException("native-ish secret"));
        d.Subscribe(_ => order.Add("second"));
        var e = d.OnLifecycleEvent(P + "Launched", null); // must not throw
        Assert.Equal(new[] { "observer", "second" }, order);
        Assert.Equal(SdkStatus.Launched, e.StatusChange);
    }
}

public class ChannelReadmeContractTests
{
    [Fact]
    public void TheOrderingContractIsDocumentedNextToTheCode()
    {
        var path = System.IO.Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Internal", "Channel", "README.md");
        var text = System.IO.File.ReadAllText(path);
        Assert.Contains("MUST be synchronous", text);
        Assert.Contains("MAY be queued", text);
        Assert.Contains("Console echo note", text);
        Assert.Contains("Filter install", text);
    }
}
