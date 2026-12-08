using System;
using System.Collections.Generic;
using System.IO;
using BugseePlugin.Internal.Adapters.Ios;
using BugseePlugin.Internal.Reports;
using Xunit;

namespace BugseePlugin.Tests.Adapters.Ios;

public class IosReportAndDataTests
{
    // iOS 7.2.0: no handler runs on the main thread any more; the SDK says per call whether it waits for the completion
    // (+[Bugsee reportHandlerCompletionAwaited], captured on the report), and that is what tells live from recovered.
    private static (IosReportHandlerRouter Router, ManualDeadlines Deadlines, bool Awaited) Router(bool awaited = true)
    {
        var d = new ManualDeadlines();
        return (new IosReportHandlerRouter(d), d, awaited);
    }

    private sealed class Counter
    {
        public int Calls;
        public Action Action => () => Calls++;
    }

    [Fact]
    public void NoHookCompletesImmediatelyOnBothCallbacks()
    {
        var (r, _, _) = Router();
        var c = new Counter();
        r.HandleBefore(new FakeIosReport(), c.Action);
        r.HandleAfter(new FakeIosReport(), c.Action);
        Assert.Equal(2, c.Calls);
        Assert.Equal(2, r.CompletedWithoutHookCount);
    }

    [Fact]
    public void HookThatCompletesCompletesTheNativeOnceEvenIfItCompletesTwice()
    {
        var (r, d, _) = Router();
        r.SetHook(new FakeHook { Before = (_, done) => { done(); done(); } });
        var c = new Counter();
        r.HandleBefore(new FakeIosReport(), c.Action);
        d.FireAll();
        Assert.Equal(1, c.Calls);
    }

    [Fact]
    public void HookThatThrowsStillCompletes()
    {
        var (r, _, _) = Router();
        r.SetHook(new FakeHook { Before = (_, _) => throw new InvalidOperationException("secret user text") });
        var c = new Counter();
        r.HandleBefore(new FakeIosReport(), c.Action);
        Assert.Equal(1, c.Calls);
        Assert.Equal(1, r.FaultedCount);
    }

    [Fact]
    public void AfterHookThatThrowsStillCompletes()
    {
        var (r, _, _) = Router();
        r.SetHook(new FakeHook { After = (_, _) => throw new InvalidOperationException("x") });
        var c = new Counter();
        r.HandleAfter(new FakeIosReport(), c.Action);
        Assert.Equal(1, c.Calls);
        Assert.Equal(1, r.FaultedCount);
    }

    [Fact]
    public void HookThatNeverCompletesIsReleasedByTheDeadlineBelowThePolicyBudget()
    {
        var (r, d, _) = Router();
        r.SetHook(new FakeHook { Before = (_, _) => { } });
        var c = new Counter();
        r.HandleBefore(new FakeIosReport(), c.Action);
        Assert.Equal(0, c.Calls);
        Assert.Equal(TimeSpan.FromSeconds(27), d.LastDelay); // live: 90 % of 30 s
        d.FireAll();
        Assert.Equal(1, c.Calls);
        d.FireAll();
        Assert.Equal(1, c.Calls);
    }

    [Fact]
    public void RecoveredPathUsesTheThreeSecondBudget()
    {
        var (r, d, _) = Router();
        r.SetHook(new FakeHook { Before = (_, _) => { } });
        r.HandleBefore(new FakeIosReport { CompletionAwaited = false }, () => { });
        Assert.Equal(TimeSpan.FromSeconds(2.7), d.LastDelay);
        Assert.Equal(IosReportHandlerRouter.DeadlineFor(ReportPath.Recovered), d.LastDelay);
    }

    /// <summary>iOS 7.2.0 (report handlers off the main thread, bugsee-cocoa#135): a live report arrives on a background queue, so the
    /// thread says nothing. The router must still give it the live 27 s budget, not the 2.7 s recovery cap it got by "not main".</summary>
    [Fact]
    public void ALiveReportOnABackgroundThreadGetsTheLiveBudget()
    {
        var (r, d, _) = Router();
        r.SetHook(new FakeHook { Before = (_, _) => { } });
        var t = new System.Threading.Thread(() => r.HandleBefore(new FakeIosReport { CompletionAwaited = true }, () => { }));
        t.Start();
        t.Join();
        Assert.Equal(TimeSpan.FromSeconds(27), d.LastDelay);
    }

    [Fact]
    public void LateCompletionAfterTheDeadlineDoesNotCompleteAgain()
    {
        var (r, d, _) = Router();
        Action? late = null;
        r.SetHook(new FakeHook { Before = (_, done) => late = done });
        var c = new Counter();
        r.HandleBefore(new FakeIosReport(), c.Action);
        d.FireAll();
        late!();
        Assert.Equal(1, c.Calls);
    }

    [Fact]
    public void AfterIsAtLeastOnceSoARepeatedDeliveryOfTheSameReportDoesNotRunTheHookAgainButCompletes()
    {
        var (r, _, _) = Router();
        var hook = new FakeHook();
        r.SetHook(hook);
        var c = new Counter();
        r.HandleAfter(new FakeIosReport { ReportId = "same" }, c.Action);
        r.HandleAfter(new FakeIosReport { ReportId = "same" }, c.Action);
        r.HandleAfter(new FakeIosReport { ReportId = "other" }, c.Action);
        Assert.Equal(2, hook.AfterCalls);
        Assert.Equal(3, c.Calls);
        Assert.Equal(1, r.DuplicateAfterCount);
    }

    [Fact]
    public void BeforeIsNotDeduplicated()
    {
        var (r, _, _) = Router();
        var hook = new FakeHook();
        r.SetHook(hook);
        r.HandleBefore(new FakeIosReport { ReportId = "same" }, () => { });
        r.HandleBefore(new FakeIosReport { ReportId = "same" }, () => { });
        Assert.Equal(2, hook.BeforeCalls);
    }

    [Fact]
    public void TheTerminatingDecisionNeverRoundTripsWhateverThePolicySays()
    {
        foreach (var path in new[] { ReportPath.Live, ReportPath.Recovered, ReportPath.EarlyCrashRecovery, ReportPath.DyingProcess })
        {
            Assert.False(ReportHandlerPolicy.ShouldRoundTripToManaged(BugseePlugin.Internal.Safety.NativePlatform.Ios, path, true));
        }
    }

    [Fact]
    public void TheGlueDoesNotForwardATerminatingReportAndCompletesItNatively()
    {
        var glue = File.ReadAllText(Path.Combine(RepoPaths.NextRoot, "src", "Bugsee.iOS.Bindings", "glue", "src", "BGSNetBridge.m"));
        Assert.Contains("if (terminating || ![delegate respondsToSelector:selector])", glue);
    }

    [Fact]
    public void ProxyValidatesSeverityAndMapsNativeZeroToNull()
    {
        var native = new FakeIosReport { Severity = 0 };
        var proxy = new IosReportProxy(native);
        Assert.Null(proxy.Severity);
        proxy.Severity = 4;
        Assert.Equal(4, native.Severity);
        Assert.Throws<ArgumentOutOfRangeException>(() => proxy.Severity = 6);
        Assert.Throws<ArgumentOutOfRangeException>(() => proxy.Severity = 0);
        Assert.Equal(4, native.Severity);
    }

    [Fact]
    public void ProxySetsLabelsWithOneAtomicReplace()
    {
        var native = new FakeIosReport();
        new IosReportProxy(native).SetLabels(new[] { "a", "b", "a" });
        Assert.Single(native.LabelSets);
        Assert.Equal(new[] { "a", "b" }, native.LabelSets[0]);
    }

    [Fact]
    public void ProxyEnforcesFiveAttachmentsAndThreeMegabytes()
    {
        var native = new FakeIosReport();
        var proxy = new IosReportProxy(native);
        Assert.False(proxy.AddAttachmentBytes(new byte[3 * 1024 * 1024 + 1], "big"));
        Assert.True(proxy.AddAttachmentBytes(new byte[3 * 1024 * 1024], "exact"));
        for (var i = 0; i < 4; i++) Assert.True(proxy.AddAttachmentBytes(new byte[1], "a" + i));
        Assert.False(proxy.AddAttachmentBytes(new byte[1], "sixth"));
        Assert.Equal(5, native.Attachments.Count);
    }

    [Fact]
    public void ProxyCountsAttachmentsTheReportAlreadyHolds()
    {
        var native = new FakeIosReport { AttachmentCount = 5 };
        Assert.False(new IosReportProxy(native).AddAttachmentBytes(new byte[1], "x"));
    }

    [Fact]
    public void ARefusalFromTheSdkGivesTheSlotBack()
    {
        var native = new FakeIosReport { Refuse = true };
        var proxy = new IosReportProxy(native);
        for (var i = 0; i < 10; i++) Assert.False(proxy.AddAttachmentBytes(new byte[1], "x"));
        native.Refuse = false;
        Assert.True(proxy.AddAttachmentBytes(new byte[1], "ok"));
    }

    [Fact]
    public void ProxyRefusesAMissingFile()
    {
        var proxy = new IosReportProxy(new FakeIosReport());
        Assert.False(proxy.AddAttachmentFile(Path.Combine(Path.GetTempPath(), "does-not-exist-" + Guid.NewGuid()), "f"));
    }

    private static string TempFile(int length)
    {
        var path = Path.Combine(Path.GetTempPath(), "ios-att-" + Guid.NewGuid().ToString("N") + ".bin");
        File.WriteAllBytes(path, new byte[length]);
        return path;
    }

    [Fact]
    public void FileAttachmentHandsTheSdkTheWrapperOwnedSnapshotWithMoveTrue()
    {
        var path = TempFile(10);
        try
        {
            var native = new FakeIosReport();
            Assert.True(new IosReportProxy(native).AddAttachmentFile(path, "f"));
            var add = Assert.Single(native.FileAdds);
            Assert.NotEqual(path, add.Path);
            Assert.True(add.Move);
            Assert.Equal(10, add.Length);
            Assert.True(File.Exists(path)); // the caller's file is untouched
            File.Delete(add.Path);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void MoveRemovesTheCallersFileOnlyAfterTheSdkAccepted()
    {
        var path = TempFile(10);
        var native = new FakeIosReport();
        Assert.True(new IosReportProxy(native).AddAttachmentFile(path, "f", move: true));
        Assert.False(File.Exists(path));
        File.Delete(native.FileAdds[0].Path);
    }

    [Fact]
    public void ARefusedFileAttachmentDeletesTheSnapshot()
    {
        var path = TempFile(10);
        try
        {
            var native = new FakeIosReport { Refuse = true };
            Assert.False(new IosReportProxy(native).AddAttachmentFile(path, "f"));
            var add = Assert.Single(native.FileAdds);
            Assert.NotEqual(path, add.Path);
            Assert.False(File.Exists(add.Path));
            Assert.True(File.Exists(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void AFileOverTheCapIsRefusedWithoutReachingTheSdk()
    {
        var path = TempFile(3 * 1024 * 1024 + 1);
        try
        {
            var native = new FakeIosReport();
            Assert.False(new IosReportProxy(native).AddAttachmentFile(path, "big"));
            Assert.Empty(native.FileAdds);
        }
        finally { File.Delete(path); }
    }

    // ---- requestData ----

    [Theory]
    [InlineData("vh")]
    [InlineData("other")]
    [InlineData("")]
    [InlineData(null)]
    public void RequestDataAnswersNilInlineExactlyOnce(string? type)
    {
        var router = new IosDataRequestRouter();
        var replies = new List<string?>();
        router.Handle(type, replies.Add);
        Assert.Equal(new string?[] { null }, replies);
    }

    [Fact]
    public void RequestDataCountsViewHierarchyApartFromUnknownTypes()
    {
        var router = new IosDataRequestRouter();
        router.Handle("vh", _ => { });
        router.Handle("zzz", _ => { });
        Assert.Equal(1, router.ViewHierarchyRequestCount);
        Assert.Equal(1, router.UnknownRequestCount);
    }

    [Fact]
    public void ARepyThatThrowsNeverUnwindsIntoTheSdk()
    {
        new IosDataRequestRouter().Handle("vh", _ => throw new InvalidOperationException("x"));
    }

    [Fact]
    public void RequestDataThroughTheCallbacksRepliesBeforeReturningEvenOffMain()
    {
        var bridge = new FakeIosBridge();
        var core = IosT.Core(bridge, new FakeMain { IsMain = false });
        core.Start();
        string? got = "unset";
        bridge.Callbacks!.OnRequestData("vh", s => got = s);
        Assert.Null(got);
    }
}
